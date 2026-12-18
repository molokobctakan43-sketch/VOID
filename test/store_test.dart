import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:sqlite3/sqlite3.dart';
import 'package:void_tracker/store.dart';

void main() {
  test('migration, deduplication, restart and undo', () {
    final dir = Directory.systemTemp.createTempSync('void-test-');
    final path = '${dir.path}/test.db';
    final sql = File('assets/sql.json').readAsStringSync();
    final config = jsonDecode(File('assets/config.json').readAsStringSync());
    var store = Store(sqlite3.open(path), sql);
    addTearDown(() {
      store.close();
      dir.deleteSync(recursive: true);
    });
    List send(List<List<Object>> batch) {
      final response = store.call({'id': 1, 'batch': batch});
      expect(response['error'], isNull);
      return response['rows'] as List;
    }

    for (final migration in config['migrations'] as List) {
      send([for (final key in migration as List) [key as String]]);
    }
    const day = '2026-12-31';
    const utc = '2026-12-31T16:59:59Z';
    send([
      ['create', 'h', 'habit', 'H', day, 127, 20, 'A', 0, ''],
      ['create', 't', 'task', 'T', day, 127, 20, 'A', 0, ''],
      ['mark', day, utc, '1', 't', 8],
      ['mark', day, utc, '1', 't', 8],
      ['mark', day, utc, '0', 'h', 8],
      ['note', day, 'test', '', utc],
    ]);
    expect(send([['total']]).first.first['total'], 30);
    send([
      ['upgrade', utc, 'h', day],
      ['upgrade', utc, 'h', day],
    ]);
    store.close();
    store = Store(sqlite3.open(path), sql);
    expect(send([['total']]).first.first['total'], 40);
    final rows = send([
      ['undo', 't', day],
      ['undo', 'h', day],
      ['total'],
      ['month', '2026-12-01', '2027-01-01'],
      ['read', day],
    ]);
    expect(rows[2].first['total'], 0);
    expect(rows[3], isEmpty);
    expect(rows[4].first['body'], 'test');
  });
}