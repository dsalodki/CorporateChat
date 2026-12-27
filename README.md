# CorporateChat

Чат на Blazor WebAssembly с ASP.NET Core API и PostgreSQL. Пользователи и сообщения сохраняются в базе данных через EF Core.

## Локальный запуск

Нужны .NET 10 SDK и PostgreSQL, доступный на `localhost:5432`. Сервер при запуске автоматически создаёт таблицы, если база данных уже создана.

1. Создайте базу `corporatechat` в PostgreSQL.
2. Сохраните строку подключения локально, не добавляя пароль в исходники:

   ```powershell
   $connectionString = Read-Host "Введите строку подключения PostgreSQL"
   dotnet user-secrets set "ConnectionStrings:Postgres" $connectionString --project CorporateChat
   ```

   Укажите сервер `localhost`, базу `corporatechat` и пользователя `postgres`. Вместо User Secrets можно передать переменную окружения `ConnectionStrings__Postgres`.
3. Запустите приложение:

   ```powershell
   dotnet run --project CorporateChat
   ```

Клиент и API обслуживаются одним сервером, cookie сессии используется для запросов к API.
