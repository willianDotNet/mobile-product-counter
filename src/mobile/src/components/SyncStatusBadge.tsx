import React from 'react';
import { StyleSheet, Text, TouchableOpacity, View } from 'react-native';

interface Props {
  isOnline: boolean;
  pendingCount: number;
  lastSyncedAt: string | null;
  isSyncing: boolean;
  onToggleOnline: () => void;
  onSyncNow: () => void;
}

export const SyncStatusBadge: React.FC<Props> = ({
  isOnline,
  pendingCount,
  lastSyncedAt,
  isSyncing,
  onToggleOnline,
  onSyncNow
}) => {
  return (
    <View style={styles.container}>
      <View style={styles.row}>
        <View style={[styles.dot, { backgroundColor: isOnline ? '#16a34a' : '#dc2626' }]} />
        <Text style={styles.statusText}>
          {isOnline ? 'Online' : 'Offline (fila local ativa)'} • {pendingCount} pendente(s)
        </Text>
      </View>

      {lastSyncedAt ? (
        <Text style={styles.subText}>Última sincronização: {lastSyncedAt}</Text>
      ) : null}

      <View style={styles.actions}>
        <TouchableOpacity style={styles.secondaryButton} onPress={onToggleOnline}>
          <Text style={styles.secondaryButtonText}>
            {isOnline ? 'Simular Offline' : 'Voltar Online'}
          </Text>
        </TouchableOpacity>

        <TouchableOpacity
          style={[styles.primaryButton, (!isOnline || isSyncing) && styles.disabledButton]}
          disabled={!isOnline || isSyncing}
          onPress={onSyncNow}
        >
          <Text style={styles.primaryButtonText}>
            {isSyncing ? 'Sincronizando...' : 'Sincronizar Agora'}
          </Text>
        </TouchableOpacity>
      </View>
    </View>
  );
};

const styles = StyleSheet.create({
  container: {
    backgroundColor: '#f8fafc',
    borderColor: '#e2e8f0',
    borderWidth: 1,
    borderRadius: 10,
    padding: 12,
    marginBottom: 12
  },
  row: {
    flexDirection: 'row',
    alignItems: 'center'
  },
  dot: {
    width: 10,
    height: 10,
    borderRadius: 5,
    marginRight: 8
  },
  statusText: {
    fontSize: 14,
    fontWeight: '600',
    color: '#0f172a'
  },
  subText: {
    fontSize: 12,
    color: '#475569',
    marginTop: 4
  },
  actions: {
    flexDirection: 'row',
    gap: 8,
    marginTop: 10
  },
  primaryButton: {
    backgroundColor: '#2563eb',
    paddingVertical: 8,
    paddingHorizontal: 12,
    borderRadius: 6
  },
  primaryButtonText: {
    color: '#ffffff',
    fontWeight: '600',
    fontSize: 13
  },
  secondaryButton: {
    backgroundColor: '#e2e8f0',
    paddingVertical: 8,
    paddingHorizontal: 12,
    borderRadius: 6
  },
  secondaryButtonText: {
    color: '#1e293b',
    fontWeight: '600',
    fontSize: 13
  },
  disabledButton: {
    opacity: 0.5
  }
});
