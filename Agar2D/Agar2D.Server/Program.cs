using Agar2D.ServerApp;

Console.WriteLine("Agar2D Server");
Console.WriteLine("Listening on 127.0.0.1:7777");

var server = new GameServer(host: "127.0.0.1", port: 7777);
await server.RunAsync();
