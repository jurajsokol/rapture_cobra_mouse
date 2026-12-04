# Project conventions

- Put each C# class, interface, and record in its own file named for the type.
  Apply this to commands, internal helpers, and test doubles as well.
- Name private fields and private properties in camelCase, starting with a
  lowercase letter and without a leading underscore.
- Never use `var` in C#; always declare variables with an explicit type.
- In constructors, use `this.` when assigning a field or property from a parameter
  with the same name, for example `this.device = device;`.
- Use dependency injection where appropriate. Prefer constructor injection for
  services that need to be shared, replaced in tests, or managed by the application.
- Generate MVVM commands with CommunityToolkit.Mvvm source-generator attributes
  such as `[RelayCommand]`, including for asynchronous commands, instead of
  writing custom command classes or manually initializing commands.
- Generate observable MVVM properties and their property-change notifications
  with CommunityToolkit.Mvvm's `[ObservableProperty]` attribute instead of
  writing notification boilerplate manually. Use `[NotifyPropertyChangedFor]`
  for dependent properties and `[NotifyCanExecuteChangedFor]` when property
  changes affect command availability.
- Always use curly braces for `if`, `else`, `while`, `do`, `for`, and `foreach`
  bodies, including bodies containing only a single statement.
