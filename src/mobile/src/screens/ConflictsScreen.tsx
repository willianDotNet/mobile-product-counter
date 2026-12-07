import React, { useState } from 'react';
import {
  FlatList,
  StyleSheet,
  Text,
  TextInput,
  TouchableOpacity,
  View
} from 'react-native';
import { CountConflict, UserRole } from '../types/inventory';

interface Props {
  conflicts: CountConflict[];
  userRole: UserRole;
  onRefresh: () => Promise<void>;
  onResolve: (
    conflictId: string,
    resolution: 'AcceptIncoming' | 'KeepExisting' | 'ManualOverride',
    overrideQuantity?: number
  ) => Promise<void>;
}

export const ConflictsScreen: React.FC<Props> = ({
  conflicts,
  userRole,
  onRefresh,
  onResolve
}) => {
  const [overrideById, setOverrideById] = useState<Record<string, string>>({});

  return (
    <View style={styles.container}>
      <View style={styles.headerRow}>
        <Text style={styles.title}>Conflitos Abertos ({conflicts.length})</Text>
        <TouchableOpacity style={styles.refreshButton} onPress={onRefresh}>
          <Text style={styles.refreshText}>Atualizar</Text>
        </TouchableOpacity>
      </View>

      {userRole !== 'supervisor' ? (
        <Text style={styles.notice}>
          Somente supervisores podem resolver conflitos. Operadores podem visualizar divergências.
        </Text>
      ) : null}

      <FlatList
        data={conflicts}
        keyExtractor={(item) => item.id}
        renderItem={({ item }) => (
          <View style={styles.card}>
            <Text style={styles.skuTitle}>
              {item.sku} — {item.productName}
            </Text>
            <Text style={styles.detail}>Motivo: {item.reason}</Text>
            <Text style={styles.detail}>
              Existente: {item.existingQuantity} ({item.existingOperator})
            </Text>
            <Text style={styles.detail}>
              Recebido: {item.incomingQuantity} ({item.incomingOperator})
            </Text>

            {userRole === 'supervisor' ? (
              <View style={styles.actionsContainer}>
                <View style={styles.buttonRow}>
                  <TouchableOpacity
                    style={styles.keepButton}
                    onPress={() => onResolve(item.id, 'KeepExisting')}
                  >
                    <Text style={styles.btnText}>Manter ({item.existingQuantity})</Text>
                  </TouchableOpacity>
                  <TouchableOpacity
                    style={styles.acceptButton}
                    onPress={() => onResolve(item.id, 'AcceptIncoming')}
                  >
                    <Text style={styles.btnText}>Aceitar ({item.incomingQuantity})</Text>
                  </TouchableOpacity>
                </View>

                <View style={styles.overrideRow}>
                  <TextInput
                    style={styles.overrideInput}
                    placeholder="Qtd manual"
                    keyboardType="numeric"
                    value={overrideById[item.id] ?? ''}
                    onChangeText={(value) =>
                      setOverrideById((prev) => ({ ...prev, [item.id]: value }))
                    }
                  />
                  <TouchableOpacity
                    style={styles.overrideButton}
                    onPress={() => {
                      const qty = Number.parseInt(overrideById[item.id] ?? '', 10);
                      if (!Number.isNaN(qty) && qty >= 0) {
                        onResolve(item.id, 'ManualOverride', qty);
                      }
                    }}
                  >
                    <Text style={styles.btnText}>Aplicar Manual</Text>
                  </TouchableOpacity>
                </View>
              </View>
            ) : null}
          </View>
        )}
        ListEmptyComponent={<Text style={styles.empty}>Nenhum conflito aberto.</Text>}
      />
    </View>
  );
};

const styles = StyleSheet.create({
  container: { flex: 1 },
  headerRow: {
    flexDirection: 'row',
    justifyContent: 'space-between',
    alignItems: 'center',
    marginBottom: 8
  },
  title: { fontSize: 16, fontWeight: '700', color: '#0f172a' },
  refreshButton: {
    backgroundColor: '#e2e8f0',
    paddingVertical: 6,
    paddingHorizontal: 10,
    borderRadius: 6
  },
  refreshText: { fontSize: 12, fontWeight: '600', color: '#1e293b' },
  notice: {
    backgroundColor: '#fef3c7',
    color: '#92400e',
    padding: 8,
    borderRadius: 6,
    fontSize: 12,
    marginBottom: 8
  },
  card: {
    backgroundColor: '#ffffff',
    borderWidth: 1,
    borderColor: '#fecaca',
    borderRadius: 8,
    padding: 10,
    marginBottom: 8
  },
  skuTitle: { fontSize: 14, fontWeight: '700', color: '#991b1b', marginBottom: 4 },
  detail: { fontSize: 12, color: '#334155', marginBottom: 2 },
  actionsContainer: { marginTop: 8, gap: 6 },
  buttonRow: { flexDirection: 'row', gap: 8 },
  keepButton: {
    flex: 1,
    backgroundColor: '#475569',
    paddingVertical: 8,
    borderRadius: 6,
    alignItems: 'center'
  },
  acceptButton: {
    flex: 1,
    backgroundColor: '#2563eb',
    paddingVertical: 8,
    borderRadius: 6,
    alignItems: 'center'
  },
  overrideRow: { flexDirection: 'row', gap: 8 },
  overrideInput: {
    flex: 1,
    borderWidth: 1,
    borderColor: '#cbd5e1',
    borderRadius: 6,
    paddingHorizontal: 8,
    paddingVertical: 6
  },
  overrideButton: {
    backgroundColor: '#d97706',
    paddingHorizontal: 12,
    justifyContent: 'center',
    borderRadius: 6
  },
  btnText: { color: '#ffffff', fontWeight: '600', fontSize: 12 },
  empty: { fontSize: 13, color: '#64748b', fontStyle: 'italic' }
});
