# Task Processor API

API ASP.NET Core para criacao, armazenamento e processamento assincrono de jobs. A solucao usa MongoDB como banco NoSQL e RabbitMQ como fila, com workers em background, controle de concorrencia e retentativas configuraveis.

## Arquitetura

- `POST /api/jobs` cria um job, salva no MongoDB com status `Pendente` e publica o identificador na fila RabbitMQ.
- Workers consomem a fila em paralelo. Antes de processar, cada worker tenta marcar o job como `EmProcessamento` com uma atualizacao atomica no MongoDB.
- Se o processamento simulado conclui, o status muda para `Concluido`.
- Se falha, o contador de tentativas aumenta. Enquanto nao atingir o limite, o job volta para `Pendente` e e reenfileirado. Ao atingir o limite, fica como `Erro`.
- `GET /api/jobs/{id}` consulta o status de um job.
- `GET /api/jobs?status=Pendente&take=50` lista jobs, com filtro opcional por status.

## Como rodar com Docker

```bash
docker compose up --build
```

A API ficara disponivel em:

- Swagger: `http://localhost:8085/swagger`
- Health check: `http://localhost:8085/health`
- RabbitMQ Management: `http://localhost:15672` (`guest` / `guest`)

## Exemplo de criacao de job

```bash
curl -X POST http://localhost:8085/api/jobs \
  -H "Content-Type: application/json" \
  -d '{
    "type": "EnviarEmail",
    "data": {
      "to": "cliente@example.com",
      "subject": "Bem-vindo",
      "delayMs": 300
    }
  }'
```

Para testar retentativas antes de concluir:

```bash
curl -X POST http://localhost:8085/api/jobs \
  -H "Content-Type: application/json" \
  -d '{
    "type": "GerarRelatorio",
    "maxAttempts": 5,
    "data": {
      "reportId": "financeiro-2026",
      "failUntilAttempt": 2
    }
  }'
```

Para testar erro permanente:

```bash
curl -X POST http://localhost:8085/api/jobs \
  -H "Content-Type: application/json" \
  -d '{
    "type": "EnviarEmail",
    "data": {
      "to": "cliente@example.com",
      "forceFail": true
    }
  }'
```

## Como rodar localmente

Suba MongoDB e RabbitMQ localmente, ou rode a aplicacao inteira pelo Docker Compose.

```bash
dotnet run --project src/TaskProcessor.Api/TaskProcessor.Api.csproj
```

Configuracoes podem ser sobrescritas por variaveis de ambiente:

- `MongoDb__ConnectionString`
- `RabbitMq__HostName`
- `JobProcessing__WorkerCount`
- `JobProcessing__DefaultMaxAttempts`
- `JobProcessing__RetryDelaySeconds`

## Status possiveis

- `Pendente`
- `EmProcessamento`
- `Concluido`
- `Erro`
