using Godot;
using Homeform;
using System;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;

public partial class ProductPageImport : Node
{
    private TcpListener? _listener;
    private Task? _server;
    private Main? _editor;
    private HomeProject? _project;
    private DateTime _started;

    public override void _Ready() => CallDeferred(nameof(Run));

    public void Run()
    {
        try
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            using var image = Image.CreateEmpty(8, 8, false, Image.Format.Rgba8);
            image.Fill(new Color("#567d62"));
            var png = image.SavePngToBuffer();
            var html = Encoding.UTF8.GetBytes("<html><meta property='og:image' content='/product.png'></html>");
            var listener = _listener;
            _server = Task.Run(async () =>
            {
                for (var i = 0; i < 2; i++)
                {
                    using var client = await listener.AcceptTcpClientAsync();
                    using var stream = client.GetStream();
                    var request = new byte[4096];
                    var received = await stream.ReadAsync(request);
                    var imageRequest = Encoding.ASCII.GetString(request, 0, received).StartsWith("GET /product.png ");
                    var body = imageRequest ? png : html;
                    var type = imageRequest ? "image/png" : "text/html; charset=utf-8";
                    var header = Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Type: {type}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                    await stream.WriteAsync(header);
                    await stream.WriteAsync(body);
                }
            });

            _editor = GD.Load<PackedScene>("res://Main.tscn").Instantiate<Main>();
            typeof(Main).GetField("_project", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(_editor, new HomeProject());
            AddChild(_editor);
            typeof(Main).GetMethod("ShowImport", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, null);
            var input = (LineEdit)typeof(Main).GetField("_imageUrlInput", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_editor)!;
            input.Text = $"http://127.0.0.1:{port}/product";
            typeof(Main).GetMethod("ImportImageUrl", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, null);
            _project = (HomeProject)typeof(Main).GetField("_project", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_editor)!;
            _started = DateTime.UtcNow;
            SetProcess(true);
            GD.Print("Product page import test started.");
        }
        catch (Exception ex) { Fail(ex.ToString()); }
    }

    public override void _Process(double delta)
    {
        if (_project == null || _editor == null) return;
        if (_project.Items.Count == 5 && _project.Items[^1].Kind == "photo" && _server?.IsCompletedSuccessfully == true)
        {
            GD.Print("Product page import passed: page metadata resolved to a local image and created a photo object.");
            _listener?.Stop();
            GetTree().Quit(0);
        }
        else if ((DateTime.UtcNow - _started).TotalSeconds > 15)
        {
            var status = (Label)typeof(Main).GetField("_status", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(_editor)!;
            Fail($"Product page image was not imported through HTTP. Status: {status.Text}; server: {_server?.Status}; items: {_project.Items.Count}");
        }
    }

    private void Fail(string message)
    {
        GD.PushError(message);
        _listener?.Stop();
        GetTree().Quit(1);
    }
}
