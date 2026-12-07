import React, { useState } from 'react';
import {
  FlatList,
  StyleSheet,
  Text,
  TextInput,
  TouchableOpacity,
  View
} from 'react-native';
import { findProductByCode, simulateNextScan } from '../services/scannerSimulator';
import { Product, QueuedCountEvent } from '../types/inventory';

interface Props {
  catalog: Product[];
  queue: QueuedCountEvent[];
  onRecordCount: (input: {
    sku: string;
    productName: string;
    countedQuantity: number;
    expectedVersion: number;
    location: string;
  }) => Promise<void>;
}

export const CountScreen: React.FC<Props> = ({ catalog, queue, onRecordCount }) => {
  const [codeInput, setCodeInput] = useState('');
  const [quantityInput, setQuantityInput] = useState('');
  const [locationInput, setLocationInput] = useState('Corredor A');
  const [scanCursor, setScanCursor] = useState(0);
  const [selectedProduct, setSelectedProduct] = useState<Product | null>(null);
  const [feedback, setFeedback] = useState<string | null>(null);

  const handleLookup = (code: string) => {
    setCodeInput(code);
    const match = findProductByCode(catalog, code);
    setSelectedProduct(match ?? null);
    setFeedback(match ? null : 'Produto não encontrado no catálogo local.');
  };

  const handleSimulateScan = () => {
    const { scannedCode, product, nextCursor } = simulateNextScan(catalog, scanCursor);
    setScanCursor(nextCursor);
    setCodeInput(scannedCode);
    setSelectedProduct(product ?? null);
    setFeedback(product ? `Código escaneado: ${scannedCode}` : `Código ${scannedCode} não catalogado.`);
  };

  const handleSave = async () => {
    if (!selectedProduct) {
      setFeedback('Selecione ou escaneie um SKU válido primeiro.');
      return;
    }

    const parsedQty = Number.parseInt(quantityInput, 10);
    if (Number.isNaN(parsedQty) || parsedQty < 0) {
      setFeedback('Informe uma quantidade inteira maior ou igual a zero.');
      return;
    }

    await onRecordCount({
      sku: selectedProduct.sku,
      productName: selectedProduct.name,
      countedQuantity: parsedQty,
      expectedVersion: selectedProduct.version,
      location: locationInput.trim() || 'Loja'
    });

    setQuantityInput('');
    setFeedback(`Contagem salva na fila local: ${selectedProduct.sku} = ${parsedQty}`);
  };

  return (
    <View style={styles.container}>
      <Text style={styles.sectionTitle}>Registrar Contagem</Text>

      <View style={styles.row}>
        <TextInput
          style={[styles.input, styles.flex1]}
          placeholder="Digite SKU ou código de barras"
          value={codeInput}
          onChangeText={handleLookup}
          autoCapitalize="characters"
        />
        <TouchableOpacity style={styles.scanButton} onPress={handleSimulateScan}>
          <Text style={styles.scanButtonText}>Simular Scan</Text>
        </TouchableOpacity>
      </View>

      {selectedProduct ? (
        <View style={styles.productCard}>
          <Text style={styles.productName}>{selectedProduct.name}</Text>
          <Text style={styles.productMeta}>
            SKU: {selectedProduct.sku} • Barras: {selectedProduct.barcode} • Versão: v{selectedProduct.version}
          </Text>
          <Text style={styles.productMeta}>
            Esperado: {selectedProduct.expectedQuantity} {selectedProduct.unit} • Última contagem:{' '}
            {selectedProduct.currentCountedQuantity ?? '—'}
          </Text>
        </View>
      ) : null}

      <View style={styles.row}>
        <TextInput
          style={[styles.input, styles.flex1]}
          placeholder="Quantidade contada"
          keyboardType="numeric"
          value={quantityInput}
          onChangeText={setQuantityInput}
        />
        <TextInput
          style={[styles.input, styles.flex1]}
          placeholder="Local (ex: Corredor A)"
          value={locationInput}
          onChangeText={setLocationInput}
        />
      </View>

      <TouchableOpacity style={styles.saveButton} onPress={handleSave}>
        <Text style={styles.saveButtonText}>Salvar Contagem Local</Text>
      </TouchableOpacity>

      {feedback ? <Text style={styles.feedback}>{feedback}</Text> : null}

      <Text style={styles.queueTitle}>Fila Local ({queue.length})</Text>
      <FlatList
        data={queue.slice().reverse()}
        keyExtractor={(item) => item.clientEventId}
        renderItem={({ item }) => (
          <View style={styles.queueItem}>
            <Text style={styles.queueItemTitle}>
              {item.sku} — {item.countedQuantity} un ({item.status})
            </Text>
            <Text style={styles.queueItemMeta}>
              ID: {item.clientEventId} • {item.location ?? 'Loja'}
            </Text>
            {item.lastError ? <Text style={styles.errorText}>{item.lastError}</Text> : null}
          </View>
        )}
        ListEmptyComponent={<Text style={styles.emptyText}>Nenhuma leitura registrada ainda.</Text>}
      />
    </View>
  );
};

const styles = StyleSheet.create({
  container: { flex: 1 },
  sectionTitle: { fontSize: 16, fontWeight: '700', color: '#0f172a', marginBottom: 8 },
  row: { flexDirection: 'row', gap: 8, marginBottom: 8 },
  flex1: { flex: 1 },
  input: {
    borderWidth: 1,
    borderColor: '#cbd5e1',
    borderRadius: 6,
    paddingHorizontal: 10,
    paddingVertical: 8,
    backgroundColor: '#ffffff'
  },
  scanButton: {
    backgroundColor: '#0f766e',
    justifyContent: 'center',
    paddingHorizontal: 12,
    borderRadius: 6
  },
  scanButtonText: { color: '#ffffff', fontWeight: '600', fontSize: 13 },
  productCard: {
    backgroundColor: '#eff6ff',
    borderColor: '#bfdbfe',
    borderWidth: 1,
    borderRadius: 8,
    padding: 10,
    marginBottom: 8
  },
  productName: { fontSize: 15, fontWeight: '700', color: '#1e3a8a' },
  productMeta: { fontSize: 12, color: '#1e40af', marginTop: 2 },
  saveButton: {
    backgroundColor: '#16a34a',
    paddingVertical: 10,
    borderRadius: 6,
    alignItems: 'center',
    marginBottom: 8
  },
  saveButtonText: { color: '#ffffff', fontWeight: '700', fontSize: 14 },
  feedback: { fontSize: 12, color: '#334155', marginBottom: 8 },
  queueTitle: { fontSize: 14, fontWeight: '700', color: '#0f172a', marginTop: 8, marginBottom: 6 },
  queueItem: {
    backgroundColor: '#ffffff',
    borderWidth: 1,
    borderColor: '#e2e8f0',
    borderRadius: 6,
    padding: 8,
    marginBottom: 6
  },
  queueItemTitle: { fontSize: 13, fontWeight: '600', color: '#0f172a' },
  queueItemMeta: { fontSize: 11, color: '#64748b', marginTop: 2 },
  errorText: { fontSize: 11, color: '#dc2626', marginTop: 2 },
  emptyText: { fontSize: 13, color: '#64748b', fontStyle: 'italic' }
});
