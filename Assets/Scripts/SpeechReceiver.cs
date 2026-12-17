using System;
using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace SpeechBubble
{
    /// <summary>Receives the words recognised by voice_filter.py over UDP (one plain word per datagram,
    /// 127.0.0.1:5005) and keeps the current filter (color and/or shape).
    /// Keyboard fallback (also the Wizard-of-Oz mode): R/B/G/Y = colors, 1-4 = sphere/cube/pyramid/torus, Backspace = clear.</summary>
    public class SpeechReceiver : MonoBehaviour
    {
        public int port = 5005;
        public bool listenUdp = true;
        public bool keyboardFallback = true;
        [Tooltip("false: a new word replaces the previous filter (one word per command). true: color AND shape combine.")]
        public bool combineWords = false;

        public ObjColor? FilterColor { get; private set; }
        public ObjShape? FilterShape { get; private set; }
        public bool FilterActive { get { return FilterColor.HasValue || FilterShape.HasValue; } }

        /// <summary>(raw word, Time.realtimeSinceStartup when Unity received it)</summary>
        public event Action<string, float> OnWord;

        UdpClient _udp;
        Thread _thread;
        volatile bool _run;
        readonly ConcurrentQueue<string> _queue = new ConcurrentQueue<string>();

        void OnEnable()
        {
            if (!listenUdp) return;
            try
            {
                _udp = new UdpClient(new IPEndPoint(IPAddress.Loopback, port));
                _run = true;
                _thread = new Thread(Listen) { IsBackground = true };
                _thread.Start();
            }
            catch (Exception e) { Debug.LogWarning("[Speech] UDP not started: " + e.Message); }
        }

        void OnDisable()
        {
            _run = false;
            if (_udp != null) { _udp.Close(); _udp = null; }
        }

        void Listen()
        {
            var ep = new IPEndPoint(IPAddress.Any, 0);
            while (_run)
            {
                try { _queue.Enqueue(Encoding.UTF8.GetString(_udp.Receive(ref ep))); }
                catch (SocketException) { if (!_run) break; }
                catch (ObjectDisposedException) { break; }
            }
        }

        void Update()
        {
            string w;
            while (_queue.TryDequeue(out w)) Apply(w);

            if (!keyboardFallback) return;
            if (Input.GetKeyDown(KeyCode.R)) Apply("red");
            if (Input.GetKeyDown(KeyCode.B)) Apply("blue");
            if (Input.GetKeyDown(KeyCode.G)) Apply("green");
            if (Input.GetKeyDown(KeyCode.Y)) Apply("yellow");
            if (Input.GetKeyDown(KeyCode.Alpha1)) Apply("circle");
            if (Input.GetKeyDown(KeyCode.Alpha2)) Apply("square");
            if (Input.GetKeyDown(KeyCode.Alpha3)) Apply("triangle");
            if (Input.GetKeyDown(KeyCode.Alpha4)) Apply("donut");
            if (Input.GetKeyDown(KeyCode.Backspace)) Apply("clear");
        }

        public void ClearFilter() { FilterColor = null; FilterShape = null; }

        public bool Matches(StudyObject o)
        {
            return (!FilterColor.HasValue || o.ColorId == FilterColor.Value)
                && (!FilterShape.HasValue || o.ShapeId == FilterShape.Value);
        }

        void Apply(string raw)
        {
            string word = (raw ?? "").Trim().ToLowerInvariant();
            if (OnWord != null) OnWord(word, Time.realtimeSinceStartup);
            switch (word)
            {
                case "red":    SetColor(ObjColor.Red); break;
                case "blue":   SetColor(ObjColor.Blue); break;
                case "green":  SetColor(ObjColor.Green); break;
                case "yellow": SetColor(ObjColor.Yellow); break;
                case "sphere": case "circle":    SetShape(ObjShape.Sphere); break;
                case "cube":   case "square":    SetShape(ObjShape.Cube); break;
                case "pyramid": case "triangle": SetShape(ObjShape.Pyramid); break;
                case "donut":  case "torus":     SetShape(ObjShape.Torus); break;
                case "reset": case "clear": ClearFilter(); break;
                default: Debug.Log("[Speech] ignored word: '" + word + "'"); return;
            }
            Debug.Log($"[Speech] '{word}' -> filter color={FilterColor} shape={FilterShape}");
        }

        void SetColor(ObjColor c) { if (!combineWords) ClearFilter(); FilterColor = c; }
        void SetShape(ObjShape s) { if (!combineWords) ClearFilter(); FilterShape = s; }
    }
}
