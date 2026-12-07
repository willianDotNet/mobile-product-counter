import React, { useCallback, useEffect, useMemo, useState } from 'react';
import {
  SafeAreaView,
  StyleSheet,
  Text,
  TouchableOpacity,
  View
} from 'react-native';
import { StatusBar } from 'expo-status-bar';
import { SyncStatusBadge } from './src/components/SyncStatusBadge';
import { ConflictsScreen } from './src/screens/ConflictsScreen';
import { CountScreen } from './src/screens/CountScreen';
import { CounterApiClient } from './src/services/apiClient';
import { OfflineQueueService } from './src/services/offlineQueue';
import { createDefaultStorage } from './src/services/storage';
import { AuthSession, CountConflict, Product, QueuedCountEvent, UserRole } from './src/types/inventory';

const API_BASE_URL = process.env.EXPO_PUBLIC_API_URL ?? 'http://localhost:5070';
const DEVICE_ID = 'expo-mobile-01';

export default function App() {
  const storage = useMemo(() => createDefaultStorage(), []);
  const queueService = useMemo(() => new OfflineQueueService(storage), [storage]);
  const apiClient = useMemo(() => new CounterApiClient(API_BASE_URL), []);

  const [session, setSession] = useState<AuthSession | null>(null);
  const [activeTab, setActiveTab] = useState<'count' | 'conflicts'>('count');
  const [isOnline, setIsOnline] = useState(true);
  const [isSyncing, setIsSyncing] = useState(false);
  const [lastSyncedAt, setLastSyncedAt] = useState<string | null>(null);
  const [catalog, setCatalog] = useState<Product[]>([]);
  const [queue, setQueue] = useState<QueuedCountEvent[]>([]);
  const [conflicts, setConflicts] = useState<CountConflict[]>([]);
  const [bannerMessage, setBannerMessage] = useState<string | null>(null);

  const refreshQueue = useCallback(async () => {
    const items = await queueService.getQueue();
    setQueue(items);
  }, [queueService]);

  const loadRemoteData = useCallback(async () => {
    if (!session || !isOnline) {
      return;
    }
    try {
      const [products, openConflicts] = await Promise.all([
        apiClient.getProducts(),
        apiClient.getConflicts('Open')
      ]);
      setCatalog(products);
      setConflicts(openConflicts);
    } catch (error) {
      setBannerMessage(error instanceof Error ? error.message : 'Falha ao carregar catálogo');
    }
  }, [apiClient, isOnline, session]);

  useEffect(() => {
    refreshQueue();
  }, [refreshQueue]);

  useEffect(() => {
    loadRemoteData();
  }, [loadRemoteData]);

  const handleDevLogin = async (username: string, role: UserRole) => {
    try {
      const newSession = await apiClient.loginDev(username, role);
      setSession(newSession);
      setBannerMessage(null);
    } catch (error) {
      setBannerMessage(error instanceof Error ? error.message : 'Erro no login Dev');
    }
  };

  const handleRecordCount = async (input: {
    sku: string;
    productName: string;
    countedQuantity: number;
    expectedVersion: number;
    location: string;
  }) => {
    await queueService.enqueueCount({
      ...input,
      deviceId: DEVICE_ID
    });
    await refreshQueue();
  };

  const handleSyncNow = async () => {
    if (!isOnline || !session) {
      return;
    }
    setIsSyncing(true);
    try {
      const summary = await queueService.flush(apiClient);
      await refreshQueue();
      await loadRemoteData();
      setLastSyncedAt(new Date().toLocaleTimeString());
      setBannerMessage(
        `Sincronização: ${summary.synced} aplicada(s), ${summary.conflicts} conflito(s), ${summary.rejected} rejeitada(s).`
      );
    } finally {
      setIsSyncing(false);
    }
  };

  const handleResolveConflict = async (
    conflictId: string,
    resolution: 'AcceptIncoming' | 'KeepExisting' | 'ManualOverride',
    overrideQuantity?: number
  ) => {
    await apiClient.resolveConflict(conflictId, resolution, overrideQuantity);
    await loadRemoteData();
  };

  const pendingCount = queue.filter((item) => item.status === 'Pending').length;

  return (
    <SafeAreaView style={styles.safeArea}>
      <StatusBar style="dark" />
      <View style={styles.container}>
        <Text style={styles.header}>Loja Contagem Ágil</Text>

        {!session ? (
          <View style={styles.loginBox}>
            <Text style={styles.loginTitle}>Entrar (Modo Dev / Keycloak Local)</Text>
            <View style={styles.loginButtons}>
              <TouchableOpacity
                style={styles.opButton}
                onPress={() => handleDevLogin('maria.operadora', 'operator')}
              >
                <Text style={styles.btnText}>Operador</Text>
              </TouchableOpacity>
              <TouchableOpacity
                style={styles.supButton}
                onPress={() => handleDevLogin('carlos.supervisor', 'supervisor')}
              >
                <Text style={styles.btnText}>Supervisor</Text>
              </TouchableOpacity>
            </View>
            {bannerMessage ? <Text style={styles.banner}>{bannerMessage}</Text> : null}
          </View>
        ) : (
          <>
            <Text style={styles.sessionInfo}>
              Usuário: {session.username} ({session.role})
            </Text>

            <SyncStatusBadge
              isOnline={isOnline}
              pendingCount={pendingCount}
              lastSyncedAt={lastSyncedAt}
              isSyncing={isSyncing}
              onToggleOnline={() => setIsOnline((prev) => !prev)}
              onSyncNow={handleSyncNow}
            />

            {bannerMessage ? <Text style={styles.banner}>{bannerMessage}</Text> : null}

            <View style={styles.tabs}>
              <TouchableOpacity
                style={[styles.tab, activeTab === 'count' && styles.activeTab]}
                onPress={() => setActiveTab('count')}
              >
                <Text style={styles.tabText}>Contagem</Text>
              </TouchableOpacity>
              <TouchableOpacity
                style={[styles.tab, activeTab === 'conflicts' && styles.activeTab]}
                onPress={() => setActiveTab('conflicts')}
              >
                <Text style={styles.tabText}>Conflitos ({conflicts.length})</Text>
              </TouchableOpacity>
            </View>

            {activeTab === 'count' ? (
              <CountScreen
                catalog={catalog}
                queue={queue}
                onRecordCount={handleRecordCount}
              />
            ) : (
              <ConflictsScreen
                conflicts={conflicts}
                userRole={session.role}
                onRefresh={loadRemoteData}
                onResolve={handleResolveConflict}
              />
            )}
          </>
        )}
      </View>
    </SafeAreaView>
  );
}

const styles = StyleSheet.create({
  safeArea: { flex: 1, backgroundColor: '#f1f5f9' },
  container: { flex: 1, padding: 16 },
  header: { fontSize: 22, fontWeight: '800', color: '#0f172a', marginBottom: 6 },
  sessionInfo: { fontSize: 12, color: '#475569', marginBottom: 8 },
  loginBox: {
    backgroundColor: '#ffffff',
    borderRadius: 10,
    padding: 16,
    borderWidth: 1,
    borderColor: '#e2e8f0',
    marginTop: 20
  },
  loginTitle: { fontSize: 15, fontWeight: '700', marginBottom: 12, color: '#0f172a' },
  loginButtons: { flexDirection: 'row', gap: 10 },
  opButton: { flex: 1, backgroundColor: '#2563eb', padding: 12, borderRadius: 8, alignItems: 'center' },
  supButton: { flex: 1, backgroundColor: '#7c3aed', padding: 12, borderRadius: 8, alignItems: 'center' },
  btnText: { color: '#ffffff', fontWeight: '700' },
  banner: {
    backgroundColor: '#e0f2fe',
    color: '#0369a1',
    padding: 8,
    borderRadius: 6,
    fontSize: 12,
    marginBottom: 8
  },
  tabs: { flexDirection: 'row', gap: 8, marginBottom: 12 },
  tab: {
    flex: 1,
    backgroundColor: '#e2e8f0',
    paddingVertical: 8,
    borderRadius: 6,
    alignItems: 'center'
  },
  activeTab: { backgroundColor: '#cbd5e1' },
  tabText: { fontWeight: '700', color: '#0f172a', fontSize: 13 }
});
