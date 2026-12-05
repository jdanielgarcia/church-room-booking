var builder = DistributedApplication.CreateBuilder(args);

builder.AddDotnetProject("web", "../ChurchRoomBooking/ChurchRoomBooking.csproj")
    .WithHttpHealthCheck("/health");

builder.Build().Run();