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

Хранение файлов s3
Конфиг garage.toml для одного узла:

toml
metadata_dir = "/var/lib/garage/meta"
data_dir = "/var/lib/garage/data"
db_engine = "sqlite"
replication_factor = 1
rpc_bind_addr = "[::]:3901"
rpc_public_addr = "127.0.0.1:3901"
rpc_secret = "<openssl rand -hex 32>"

[s3_api]
s3_region = "garage"
api_bind_addr = "[::]:3900"
root_domain = ".s3.example.com"

в командной строке (предварительно установив докер)
docker run -d --name garage -p 3900:3900 -p 3901:3901 -p 3902:3902 -p 3903:3903 -v "%cd%\garage.toml:/etc/garage.toml" -v "%cd%\data:/var/lib/garage/data" -v "%cd%\meta:/var/lib/garage/meta" dxflrs/garage:v2.1.0 server

нужно установить 
winget install Amazon.AWSCLI

потом
1. Узнайте NODE_ID

cmd
docker exec garage /garage status
В выводе найдите ID узла. Это строка из шестнадцатеричных символов в колонке ID, и первых 4–16 символов достаточно.

2. Назначьте роль и примените layout

Подставьте свой ID вместо NODE_ID:

cmd
docker exec garage /garage layout assign -z dc1 -c 100G NODE_ID
docker exec garage /garage layout apply --version 1
Значение 100G задаёт ёмкость для расчёта размещения. Оно не ограничивает размер бакета. Укажите значение меньше свободного места на диске.

3. Создайте бакет и ключ

cmd
docker exec garage /garage bucket create files
docker exec garage /garage key create app-key
Вторая команда выведет Key ID (начинается с GK) и Secret key. Сохраните оба значения, они понадобятся в ASP.NET Core .

4. Выдайте ключу доступ к бакету

cmd
docker exec garage /garage bucket allow --read --write --owner files --key app-key
docker exec garage /garage bucket info files
Последняя команда нужна для проверки прав.

5. Проверьте загрузку (по желанию)

Если установлен AWS CLI:

cmd
set AWS_ACCESS_KEY_ID=GK...

docker exec garage /garage key info app-key --show-secret

set AWS_SECRET_ACCESS_KEY=ваш_secret
set AWS_DEFAULT_REGION=garage
aws --endpoint-url http://localhost:3900 s3 ls s3://files/
