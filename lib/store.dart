import 'dart:convert';

import 'package:sqlite3/sqlite3.dart';

/// Only operations from the bundled manifest can reach the database.
final class Store {
  Store(this.database, String manifest)
      : statements = Map<String, String>.from(jsonDecode(manifest) as Map) {
    database.execute('PRAGMA foreign_keys=ON');
    database.execute('PRAGMA busy_timeout=4000');
  }

  final Database database;
  final Map<String, String> statements;

  Map<String, Object?> call(Object? raw) {
    Object? id;
    var active = false;
    try {
      final request = (raw is String ? jsonDecode(raw) : raw) as Map;
      id = request['id'] as int;
      final results = <List<Map<String, Object?>>>[];
      database.execute('BEGIN IMMEDIATE');
      active = true;
      for (final command in request['batch'] as List) {
        final fields = command as List;
        final sql = statements[fields.first]!;
        final args = fields.skip(1).map((v) => v.toString()).toList();
        if (sql.startsWith('SELECT') || sql == 'PRAGMA user_version') {
          final rows = database.select(sql, args);
          results.add([for (final row in rows) Map<String, Object?>.of(row)]);
        } else {
          database.execute(sql, args);
          results.add([]);
        }
      }
      database.execute('COMMIT');
      active = false;
      return {'id': id, 'rows': results};
    } catch (_) {
      if (active) database.execute('ROLLBACK');
      return {'id': id, 'error': true};
    }
  }

  void close() => database.close();
}