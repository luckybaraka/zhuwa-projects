using OrderProcessing.ConsoleApp;

// Composition root: the real console and the real clock.
return new OrdersApp(Console.Out, Console.Error, TimeProvider.System).Run(args);
