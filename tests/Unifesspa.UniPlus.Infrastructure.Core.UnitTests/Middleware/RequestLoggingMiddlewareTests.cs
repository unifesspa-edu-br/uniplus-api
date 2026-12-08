namespace Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware;

using AwesomeAssertions;

using Microsoft.AspNetCore.Http;

using Serilog.Events;

using Unifesspa.UniPlus.Infrastructure.Core.Middleware;

using static Unifesspa.UniPlus.Infrastructure.Core.UnitTests.Middleware.ApoioDeRequestLogging;

public class RequestLoggingMiddlewareTests
{
    [Fact]
    public async Task InvokeAsync_DeveChamarProximoMiddleware()
    {
        DefaultHttpContext context = CriarContexto("GET", "/api/recurso");
        bool proximoFoiChamado = false;

        RequestLoggingMiddleware middleware = CriarMiddleware(_ =>
        {
            proximoFoiChamado = true;
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        proximoFoiChamado.Should().BeTrue();
    }

    [Theory]
    [InlineData(200)]
    [InlineData(201)]
    [InlineData(204)]
    [InlineData(301)]
    [InlineData(399)]
    public async Task InvokeAsync_StatusAbaixo400_DeveLogarNoNivelInformation(int statusCode)
    {
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", "/api/x", statusCode);

        eventos.Should().ContainSingle();
        eventos[0].Level.Should().Be(LogEventLevel.Information);
    }

    [Theory]
    [InlineData(400)]
    [InlineData(401)]
    [InlineData(404)]
    [InlineData(422)]
    [InlineData(499)]
    public async Task InvokeAsync_Status4xx_DeveLogarNoNivelWarning(int statusCode)
    {
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("POST", "/api/x", statusCode);

        eventos.Should().ContainSingle();
        eventos[0].Level.Should().Be(LogEventLevel.Warning);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(502)]
    [InlineData(503)]
    public async Task InvokeAsync_Status5xx_DeveLogarNoNivelError(int statusCode)
    {
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", "/api/x", statusCode);

        eventos.Should().ContainSingle();
        eventos[0].Level.Should().Be(LogEventLevel.Error);
    }

    [Fact]
    public async Task InvokeAsync_DeveIncluirPropriedadesMethodPathStatusEDuracao()
    {
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("POST", "/api/editais", 201);

        LogEvent log = eventos.Should().ContainSingle().Subject;
        log.Properties["Method"].ToString().Trim('"').Should().Be("POST");
        log.Properties["Path"].ToString().Trim('"').Should().Be("/api/editais");
        log.Properties["StatusCode"].ToString().Should().Be("201");
        double elapsed = double.Parse(log.Properties["ElapsedMs"].ToString(), System.Globalization.CultureInfo.InvariantCulture);
        elapsed.Should().BeGreaterThanOrEqualTo(0d);
        // Tipo preservado como ScalarValue de double: testar o tipo subjacente
        // evita regressão que reintroduza truncamento para long.
        ((ScalarValue)log.Properties["ElapsedMs"]).Value.Should().BeOfType<double>();
    }

    [Fact]
    public async Task InvokeAsync_ComQueryStringSensivel_DeveRegistrarValorMascarado()
    {
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", "/api/candidatos", 200, query: "?cpf=12345678900&page=1");

        LogEvent log = eventos.Should().ContainSingle().Subject;
        string queryValue = log.Properties["Query"].ToString().Trim('"');
        queryValue.Should().Be("?cpf=***&page=1");
        queryValue.Should().NotContain("12345678900");
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/health/ready")]
    [InlineData("/health/live")]
    [InlineData("/metrics")]
    public async Task InvokeAsync_ComPathSilenciadoESucesso_NaoDeveEmitirLog(string path)
    {
        // Probes Kubernetes (liveness/readiness) batem endpoints de infra a
        // cada poucos segundos. Silenciar respostas bem-sucedidas evita
        // saturar observabilidade com tráfego sem valor acionável, preservando
        // signal-to-noise útil para debugging.
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", path, 200);

        eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/HEALTH")]
    [InlineData("/Health")]
    [InlineData("/HeAlTh/ReAdY")]
    public async Task InvokeAsync_ComPathSilenciadoEmGrafiaVariada_DeveIgnorarCaseInsensitive(string path)
    {
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", path, 200);

        eventos.Should().BeEmpty();
    }

    [Fact]
    public async Task InvokeAsync_ComPathSilenciadoEQueryString_DeveContinuarSilenciandoPorqueHttpRequestPathExcluiQuery()
    {
        // Regressão explícita: ASP.NET separa HttpRequest.Path e HttpRequest.QueryString
        // em propriedades distintas. Um atacante (ou ferramenta de probe) que inclua
        // query params em /health não consegue driblar o silêncio — o path comparado
        // é exatamente "/health".
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", "/health", 200, query: "?cpf=12345678900&v=1");

        eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/health/")]
    [InlineData("/metrics/")]
    public async Task InvokeAsync_ComPathSilenciadoETrailingSlash_DeveSilenciar(string path)
    {
        // Clientes (proxies, load balancers, Kubernetes probes) podem adicionar
        // trailing slash ao path. Sem normalização, `/health/` escaparia do match
        // exato contra `/health` — fazendo com que metade das probes caísse no
        // log operacional.
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", path, 200);

        eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/health/db")]
    [InlineData("/health/redis")]
    [InlineData("/health/db/postgresql")]
    [InlineData("/metrics/prometheus")]
    public async Task InvokeAsync_ComSubpathDePathSilenciado_DeveSilenciar(string path)
    {
        // Libraries como AspNetCore.HealthChecks.UI expõem subpaths granulares.
        // Match por prefixo com boundary em `/` permite silenciar a família
        // inteira declarando apenas o prefixo-pai.
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", path, 200);

        eventos.Should().BeEmpty();
    }

    [Theory]
    [InlineData("/healthy")]       // "/health" + "y" — não é subpath
    [InlineData("/health-ui")]     // "/health" + "-ui" — não é subpath
    [InlineData("/healthcheck")]   // "/health" + "check" — não é subpath
    [InlineData("/metricsxpto")]   // "/metrics" + "xpto" — não é subpath
    public async Task InvokeAsync_ComPathSimilarMasSemBoundary_NaoDeveSilenciar(string path)
    {
        // Boundary guard: prefix match só aceita `/` como separador após o prefixo.
        // Caso contrário, rotas de negócio com nomes que começam com "health"
        // ("/healthy", "/health-report") cairiam silenciosamente no vazio.
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", path, 200);

        eventos.Should().ContainSingle();
        eventos[0].Level.Should().Be(LogEventLevel.Information);
    }

    [Theory]
    [InlineData(500)]
    [InlineData(503)]
    public async Task InvokeAsync_ComPathSilenciadoERespostaErro_DeveLogarParaVisibilidadeDeFalha(int statusCode)
    {
        // Health check que retorna 503 (dependência down) é informação crítica —
        // silêncio em erros equivale a apagar alarme. Mantemos o log.
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", "/health", statusCode);

        eventos.Should().ContainSingle();
        eventos[0].Level.Should().Be(LogEventLevel.Error);
    }

    [Fact]
    public async Task InvokeAsync_ComListaDePrefixosVazia_DeveLogarTodosOsPathsIncluindoHealth()
    {
        // A lista vazia desativa o silenciamento; os valores padrão não devem ser restaurados.
        RequestLoggingOptions opcoes = CriarOpcoesSemPrefixos();

        List<LogEvent> eventosHealth = await ExecutarERetornarLogsAsync("GET", "/health", 200, opcoes: opcoes);
        List<LogEvent> eventosMetrics = await ExecutarERetornarLogsAsync("GET", "/metrics", 200, opcoes: opcoes);

        eventosHealth.Should().ContainSingle();
        eventosHealth[0].Level.Should().Be(LogEventLevel.Information);
        eventosMetrics.Should().ContainSingle();
        eventosMetrics[0].Level.Should().Be(LogEventLevel.Information);
    }

    [Fact]
    public async Task InvokeAsync_ComListaDePrefixosSilenciadosCustomizada_DeveRespeitarConfiguracaoInjetada()
    {
        RequestLoggingOptions opcoes = new();
        opcoes.PrefixosSilenciados.Clear();
        opcoes.PrefixosSilenciados.Add("/custom/noise");
        List<LogEvent> eventos = await ExecutarERetornarLogsAsync("GET", "/custom/noise", 200, opcoes: opcoes);
        List<LogEvent> eventosHealth = await ExecutarERetornarLogsAsync("GET", "/health", 200, opcoes: opcoes);

        // /custom/noise silenciado por config; /health volta a ser logado porque
        // a lista customizada substituiu a default.
        eventos.Should().BeEmpty();
        eventosHealth.Should().ContainSingle();
    }

}
