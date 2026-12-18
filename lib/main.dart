import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:path_provider/path_provider.dart';
import 'package:sqlite3/sqlite3.dart';
import 'package:webview_flutter/webview_flutter.dart' as mobile;
import 'package:webview_windows/webview_windows.dart' as desktop;

import 'store.dart';

Future<String> asset(String name) => rootBundle.loadString('assets/$name');

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  final config = jsonDecode(await asset('config.json')) as Map;
  runApp(MaterialApp(
    debugShowCheckedModeBanner: false,
    title: config['name'] as String,
    theme: ThemeData.dark().copyWith(
      scaffoldBackgroundColor: const Color(0xff090a0d),
    ),
    home: const Today(),
  ));
}

class Today extends StatefulWidget {
  const Today({super.key});

  @override
  State<Today> createState() => _TodayState();
}

class _TodayState extends State<Today> {
  Store? store;
  desktop.WebviewController? pc;
  StreamSubscription<dynamic>? messages;
  Widget content = const Center(child: CircularProgressIndicator());

  @override
  void initState() {
    super.initState();
    unawaited(start());
  }

  Future<void> start() async {
    try {
      final dir = Platform.isWindows
          ? Directory('${Platform.environment['LOCALAPPDATA']}\\VOID')
          : await getApplicationSupportDirectory();
      await dir.create(recursive: true);
      final sql = await asset('sql.json');
      var html = await asset('index.html');
      for (final entry in const {
        'CONFIG': 'config.json',
        'STYLE': 'style.css',
        'CORE': 'core.js',
        'WIDGETS': 'widgets.js',
        'APP': 'app.js',
      }.entries) {
        html = html.replaceFirst('/*${entry.key}*/', await asset(entry.value));
      }
      Future<String> binary(String name) async {
        final data = await rootBundle.load('assets/$name');
        return base64Encode(data.buffer.asUint8List(data.offsetInBytes, data.lengthInBytes));
      }
      final media = {
        'fonts': jsonDecode(await asset('fonts.json')),
        'ofl': await asset('OFL.txt'),
        'portrait': await binary('portrait.png'),
        'attached': [await binary('font0.ttf'), await binary('font1.ttf')],
      };
      final scripts = [
        'const media=${jsonEncode(media)};',
        await asset('studio.js'),
        await asset('health.js'),
        await asset('orbit.js'),
      ];
      html = html.replaceFirst('/*STUDIO*/', scripts.join('\n'));
      if (!mounted) return;
      store = Store(sqlite3.open('${dir.path}/void.db'), sql);

      String reply(Object? data) {
        final message = jsonEncode(store!.call(data));
        return 'window.voidReply($message);';
      }

      if (Platform.isWindows) {
        final controller = desktop.WebviewController();
        pc = controller;
        await controller.initialize();
        if (!mounted) return;
        messages = controller.webMessage.listen((msg) async {
          if (mounted) await controller.executeScript(reply(msg));
        });
        await controller.loadStringContent(html);
        if (mounted) setState(() => content = desktop.Webview(controller));
      } else {
        final controller = mobile.WebViewController();
        await controller.setJavaScriptMode(mobile.JavaScriptMode.unrestricted);
        await controller.addJavaScriptChannel(
          'VoidDart',
          onMessageReceived: (msg) async {
            if (mounted) await controller.runJavaScript(reply(msg.message));
          },
        );
        await controller.setNavigationDelegate(mobile.NavigationDelegate(
          onNavigationRequest: (request) =>
              request.url.startsWith('data:text/html') ||
                      request.url == 'about:blank'
                  ? mobile.NavigationDecision.navigate
                  : mobile.NavigationDecision.prevent,
        ));
        await controller.loadHtmlString(html);
        if (!mounted) return;
        setState(() => content = mobile.WebViewWidget(controller: controller));
      }
    } catch (_) {
      if (!mounted) return;
      setState(() {
        content = const Center(
          child: Text('Проверьте доступ к локальной базе и установку WebView.'),
        );
      });
    }
  }

  @override
  void dispose() {
    messages?.cancel();
    pc?.dispose();
    store?.close();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) => Scaffold(
        body: SafeArea(child: content),
      );
}