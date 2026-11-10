#r "System.Configuration"
using System.Configuration;
using System;

// Read configuration values
var url = ConfigurationManager.AppSettings["Supabase:Url"];
var key = ConfigurationManager.AppSettings["Supabase:ServiceRoleKey"];
var brevoHost = ConfigurationManager.AppSettings["EmailSettings:Host"];
var brevoPort = ConfigurationManager.AppSettings["EmailSettings:Port"];
var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");

Console.WriteLine($"ASPNETCORE_ENVIRONMENT: {env}");
Console.WriteLine($"Supabase:Url: {url}");
Console.WriteLine($"Supabase:ServiceRoleKey: {key}");
Console.WriteLine($"EmailSettings:Host: {brevoHost}");
Console.WriteLine($"EmailSettings:Port: {brevoPort}");
