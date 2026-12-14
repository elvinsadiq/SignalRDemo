using System.Windows;
using Microsoft.AspNetCore.SignalR.Client;
using SignalRApp.Contracts;
using System;
using System.Threading.Tasks;

namespace WPFClient
{
    public partial class MainWindow : Window
    {
        HubConnection connection;
        HubConnection counterConnection;

        public MainWindow()
        {
            InitializeComponent();

            connection = new HubConnectionBuilder()
                .WithUrl($"https://localhost:7239{HubRoutes.Chat}")
                .WithAutomaticReconnect()
                .Build();

            counterConnection = new HubConnectionBuilder()
                .WithUrl($"https://localhost:7239{HubRoutes.Counter}")
                .WithAutomaticReconnect()
                .Build();

            connection.Reconnecting += (sender) =>
            {
                this.Dispatcher.Invoke(() =>
                {
                    var newMessage = "Attempting to reconnect ...";
                    messages.Items.Add(newMessage);
                });

                return Task.CompletedTask;
            };

            connection.Reconnected += (sender) =>
            {
                this.Dispatcher.Invoke(() =>
                {
                    var newMessage = "Reconnected to the server";
                    messages.Items.Clear();
                    messages.Items.Add(newMessage);
                });

                return Task.CompletedTask;
            };

            connection.Closed += (sender) =>
            {
                this.Dispatcher.Invoke(() =>
                {
                    var newMessage = "Connection closed";
                    messages.Items.Add(newMessage);
                    openConnection.IsEnabled = true;
                    sendMessage.IsEnabled = false;
                });

                return Task.CompletedTask;
            };
        }

        private async void openConnection_Click(object sender, RoutedEventArgs e)
        {
            connection.On<ChatMessage>(nameof(IChatClient.ReceiveMessage), (payload) =>
            {
                this.Dispatcher.Invoke(() =>
                {
                    var newMessage = $"{payload.User}: {payload.Text}";
                    messages.Items.Add(newMessage);
                });
            });

            try
            {
                await connection.StartAsync();
                messages.Items.Add("Connection Started");
                openConnection.IsEnabled = false;
                sendMessage.IsEnabled = true;
            }
            catch (Exception ex)
            {
                messages.Items.Add(ex.Message);
            }
        }

        private async void sendMessage_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await connection.InvokeAsync(nameof(IChatHub.SendMessage), "WPF Client", messageInptut.Text);
            }
            catch (Exception ex)
            {
                messages.Items.Add(ex.Message);
            }
        }

        private async void openCounter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await counterConnection.StartAsync();
                openCounter.IsEnabled = false;
            }
            catch (Exception ex)
            {
                messages.Items.Add(ex.Message);
            }
        }

        private async void incrementCounter_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                await counterConnection.InvokeAsync(nameof(ICounterHub.AddToTotal), "WPF Client", 3);
            }
            catch (Exception ex)
            {
                messages.Items.Add(ex.Message);
            }
        }
    }
}