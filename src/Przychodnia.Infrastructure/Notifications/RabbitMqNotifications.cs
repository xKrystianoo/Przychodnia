using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Przychodnia.Application;
using Przychodnia.Infrastructure.Persistence;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace Przychodnia.Infrastructure.Notifications;

public sealed class RabbitMqNotifications : INotificationPublisher, IHostedService, IDisposable
{
    public const string QueueName = "appointment.events";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<RabbitMqNotifications> _logger;
    private readonly ConnectionFactory _factory;
    private IConnection? _publisherConnection;
    private IModel? _publisherChannel;
    private IConnection? _consumerConnection;
    private IModel? _consumerChannel;

    public RabbitMqNotifications(IServiceScopeFactory scopes, ILogger<RabbitMqNotifications> logger, string host, string user, string password)
    {
        _scopes = scopes;
        _logger = logger;
        _factory = new ConnectionFactory
        {
            HostName = host,
            UserName = user,
            Password = password,
            DispatchConsumersAsync = false
        };
    }

    public Task PublishAsync(VisitNotice notice, CancellationToken cancellationToken)
    {
        try
        {
            EnsurePublisher();
            if (_publisherChannel is null)
            {
                return Task.CompletedTask;
            }

            var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(notice, Json));
            _publisherChannel.BasicPublish("", QueueName, body: body);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Nie wysłano powiadomienia do RabbitMQ. Wizyta została zapisana.");
        }

        return Task.CompletedTask;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = Task.Run(() => Listen(cancellationToken), cancellationToken);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        Dispose();
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        _consumerChannel?.Dispose();
        _consumerConnection?.Dispose();
        _publisherChannel?.Dispose();
        _publisherConnection?.Dispose();
    }

    private void EnsurePublisher()
    {
        if (_publisherChannel is not null)
        {
            return;
        }

        _publisherConnection = _factory.CreateConnection();
        _publisherChannel = _publisherConnection.CreateModel();
        _publisherChannel.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false);
    }

    private void Listen(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                _consumerConnection = _factory.CreateConnection();
                _consumerChannel = _consumerConnection.CreateModel();
                _consumerChannel.QueueDeclare(QueueName, durable: true, exclusive: false, autoDelete: false);
                var consumer = new EventingBasicConsumer(_consumerChannel);
                consumer.Received += (_, delivery) => OnMessage(_consumerChannel, delivery);
                _consumerChannel.BasicConsume(QueueName, autoAck: false, consumer);
                _logger.LogInformation("Konsument RabbitMQ nasłuchuje kolejki {Queue}.", QueueName);
                return;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "Czekam na RabbitMQ.");
                Thread.Sleep(TimeSpan.FromSeconds(2));
            }
        }
    }

    private void OnMessage(IModel channel, BasicDeliverEventArgs delivery)
    {
        try
        {
            var notice = JsonSerializer.Deserialize<VisitNotice>(delivery.Body.Span, Json);
            if (notice is null)
            {
                channel.BasicAck(delivery.DeliveryTag, false);
                return;
            }

            using var scope = _scopes.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ClinicDbContext>();
            db.Notifications.Add(new NotificationRecord
            {
                Id = Guid.NewGuid(),
                AppointmentId = notice.AppointmentId,
                Kind = notice.Kind,
                Summary = notice.Summary,
                ReceivedAt = DateTime.UtcNow
            });
            db.SaveChanges();
            channel.BasicAck(delivery.DeliveryTag, false);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Nie udało się zapisać powiadomienia z kolejki.");
            channel.BasicNack(delivery.DeliveryTag, false, false);
        }
    }
}
