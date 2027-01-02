namespace Unifesspa.UniPlus.Verificador.UnitTests;

using System.Diagnostics.Metrics;
using System.Security.Cryptography;

using AwesomeAssertions;

using Microsoft.Extensions.Logging;

using Unifesspa.UniPlus.Verificador.Antivirus;
using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Configuracao;
using Unifesspa.UniPlus.Verificador.Contratos;
using Unifesspa.UniPlus.Verificador.Observabilidade;
using Unifesspa.UniPlus.Verificador.Verificacao;

public sealed class VerificarArquivoHandlerFalhasTests
{
    public static TheoryData<Exception, string> FalhasTransitorias => new()
    {
        { new ClamdIndisponivelException("fora do ar"), "clamd" },
        { new ArmazenamentoException("403"), "minio" },
    };

    [Theory(DisplayName = "Falha transitória propaga o mesmo erro e é contada na origem")]
    [MemberData(nameof(FalhasTransitorias))]
    public async Task Verificar_FalhaTransitoria_PropagaEContaNaOrigem(Exception falha, string origem)
    {
        ArmazenamentoFalso armazenamento = ArmazenamentoComPdfSemSenha();
        IArmazenamentoDeArquivos usado = falha is ArmazenamentoException ? new ArmazenamentoComFalhaNaPromocao(armazenamento, falha) : armazenamento;
        using CapturaDosErros erros = new();
        ClamdFalso clamd = new() { Falha = falha as ClamdException };
        VerificarArquivoHandler handler = Cenario.Handler(usado, clamd, erros.Metricas, new());
        Func<Task<ResultadoDaVerificacaoDeArquivo>> acao = () => handler.Verificar(Cenario.Pedido(), CancellationToken.None);

        await acao.Should().ThrowAsync<Exception>().Where(excecao => ReferenceEquals(excecao, falha));
        erros.Origens.Should().Equal(origem);
    }

    [Fact(DisplayName = "Erro permanente do clamd recusa por segurança e é contado como erro do clamd")]
    public async Task Verificar_ErroPermanenteDoClamd_RecusaEContaErroDoClamd()
    {
        using CapturaDosErros erros = new();
        ClamdFalso clamd = new() { Falha = new ClamdErroPermanenteException("resposta inesperada") };

        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(ArmazenamentoComPdfSemSenha(), clamd, erros.Metricas, new())
            .Verificar(Cenario.Pedido(), CancellationToken.None);

        resultado.Motivo.Should().Be(MotivoDaRecusa.NaoPassouNaVerificacaoDeSeguranca);
        erros.Origens.Should().Equal("clamd");
    }

    [Fact(DisplayName = "Definitivo sem SHA-256 é recusado e contado como erro do armazenamento")]
    public async Task Verificar_DefinitivoSemHash_ContaErroDoMinio()
    {
        ArmazenamentoFalso armazenamento = new() { Definitivo = new ObjetoArmazenado("\"d\"", 2048, null, Cenario.ETag) };
        using CapturaDosErros erros = new();

        await Cenario.Handler(armazenamento, new ClamdFalso(), erros.Metricas, new()).Verificar(Cenario.Pedido(), CancellationToken.None);

        erros.Origens.Should().Equal("minio");
    }

    [Fact(DisplayName = "Definitivo de outra versão resulta em reenvio necessário")]
    public async Task Verificar_DefinitivoDeOutraVersao_ReenvioNecessario()
    {
        ArmazenamentoFalso armazenamento = new() { Definitivo = new ObjetoArmazenado("\"d\"", 2048, "abc123", "\"outra\"") };

        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(armazenamento, new ClamdFalso()).Verificar(Cenario.Pedido(), CancellationToken.None);

        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.ReenvioNecessario);
        armazenamento.Remocoes.Should().Be(0);
    }

    [Fact(DisplayName = "O hash e o tamanho promovidos são os do arquivo inteiro, mesmo depois de o clamd ler o fluxo até o fim")]
    public async Task Verificar_ConteudoAprovado_PromoveOArquivoInteiro()
    {
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = Cenario.Fixture("sem-senha.pdf") };
        ClamdFalso clamd = new();
        string esperado = Convert.ToHexStringLower(SHA256.HashData(armazenamento.Conteudo));

        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(armazenamento, clamd).Verificar(Cenario.Pedido(), CancellationToken.None);

        resultado.HashSha256.Should().Be(esperado);
        armazenamento.Sha256Promovido.Should().Be(esperado);
        armazenamento.ConteudoPromovido.Should().Equal(armazenamento.Conteudo);
        resultado.TamanhoBytes.Should().Be(armazenamento.Conteudo.Length);
        resultado.Formato.Should().Be(FormatoDoArquivo.Pdf);
        clamd.PrimeiroByteLido.Should().Be(armazenamento.Conteudo[0]);
    }

    [Fact(DisplayName = "PDF com senha é recusado antes de o antivírus ser consultado, mesmo que o antivírus apontasse ameaça")]
    public async Task Verificar_PdfComSenhaEAmeaca_RecusaPelaSenha()
    {
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = Cenario.Fixture("senha-de-abertura.pdf") };
        ClamdFalso clamd = new() { Resposta = new ResultadoDoClamd(true, "Eicar-Test-Signature") };

        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(armazenamento, clamd).Verificar(Cenario.Pedido(), CancellationToken.None);

        resultado.Motivo.Should().Be(MotivoDaRecusa.PdfComSenha);
        clamd.Verificacoes.Should().Be(0);
    }

    [Theory(DisplayName = "Leitura do PDF que não termina é contada e avisada, e quem decide é o antivírus")]
    [InlineData(false, VeredictoDaVerificacao.Verificado)]
    [InlineData(true, VeredictoDaVerificacao.Recusado)]
    public async Task Verificar_LeituraDoPdfNaoConcluida_DeixaADecisaoComOAntivirus(bool ameaca, VeredictoDaVerificacao esperado)
    {
        using CapturaDosErros erros = new();
        AvisosDoHandler avisos = new();
        ClamdFalso clamd = new() { Resposta = new ResultadoDoClamd(ameaca, null) };
        PedidoDeVerificacaoDeArquivo pedido = Cenario.Pedido();
        SenhaFalsa senha = new() { Resposta = RespostaSobreASenha.NaoConcluida };

        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(ArmazenamentoComPdfSemSenha(), clamd, erros.Metricas, new(), senha, avisos)
            .Verificar(pedido, CancellationToken.None);

        resultado.Veredicto.Should().Be(esperado);
        clamd.Verificacoes.Should().Be(1);
        erros.Origens.Should().Equal("pdf");
        avisos.Mensagens.Should().ContainSingle(mensagem => mensagem.Contains("leitura do PDF não terminou", StringComparison.Ordinal))
            .Which.Should().Contain(pedido.ArquivoId.ToString());
    }

    [Theory(DisplayName = "A conferência da senha só acontece no arquivo declarado como PDF")]
    [InlineData(FormatoDoArquivo.Pdf, 1)]
    [InlineData(FormatoDoArquivo.Png, 0)]
    public async Task Verificar_ConferenciaDaSenha_SoParaPdf(FormatoDoArquivo formato, int conferencias)
    {
        byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        ArmazenamentoFalso armazenamento = new()
        {
            Envio = Cenario.EnvioComETag(Cenario.ETag),
            Conteudo = formato == FormatoDoArquivo.Png ? png : Cenario.Fixture("sem-senha.pdf"),
        };
        SenhaFalsa senha = new();

        await Cenario.Handler(armazenamento, new ClamdFalso(), new MetricasDoVerificador(TimeProvider.System), new(), senha)
            .Verificar(Cenario.Pedido(formato), CancellationToken.None);

        senha.Conferencias.Should().Be(conferencias);
    }

    [Fact(DisplayName = "Formato diferente do declarado é recusado antes da conferência de senha e do antivírus")]
    public async Task Verificar_FormatoDiferenteComSenhaEAmeaca_RecusaPeloFormato()
    {
        ArmazenamentoFalso armazenamento = new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = [0xFF, 0xD8, 0xFF, 0xE0] };
        ClamdFalso clamd = new() { Resposta = new ResultadoDoClamd(true, "Eicar-Test-Signature") };
        SenhaFalsa senha = new() { Resposta = RespostaSobreASenha.PedeSenha };

        ResultadoDaVerificacaoDeArquivo resultado = await Cenario.Handler(armazenamento, clamd, new MetricasDoVerificador(TimeProvider.System), new(), senha)
            .Verificar(Cenario.Pedido(FormatoDoArquivo.Pdf), CancellationToken.None);

        resultado.Motivo.Should().Be(MotivoDaRecusa.FormatoNaoCorresponde);
        senha.Conferencias.Should().Be(0);
        clamd.Verificacoes.Should().Be(0);
    }

    [Theory(DisplayName = "O arquivo temporário é apagado ao fim da verificação, inclusive na falha")]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Verificar_FalhaOuSucesso_ApagaOArquivoTemporario(bool clamdFalha)
    {
        using DiretorioDeTeste diretorio = new();
        ClamdFalso clamd = new() { Falha = clamdFalha ? new ClamdIndisponivelException("fora do ar") : null };
        VerificadorOptions opcoes = new() { DiretorioTemporario = diretorio.Caminho };
        VerificarArquivoHandler handler = Cenario.Handler(ArmazenamentoComPdfSemSenha(), clamd, new MetricasDoVerificador(TimeProvider.System), opcoes);

        await Record.ExceptionAsync(() => handler.Verificar(Cenario.Pedido(), CancellationToken.None));

        clamd.Verificacoes.Should().Be(1);
        Directory.EnumerateFileSystemEntries(diretorio.Caminho).Should().BeEmpty();
    }

    private static ArmazenamentoFalso ArmazenamentoComPdfSemSenha() =>
        new() { Envio = Cenario.EnvioComETag(Cenario.ETag), Conteudo = Cenario.Fixture("sem-senha.pdf") };

    private sealed class ArmazenamentoComFalhaNaPromocao(ArmazenamentoFalso interno, Exception falha) : IArmazenamentoDeArquivos
    {
        public Task<ObjetoArmazenado?> ConsultarDefinitivoAsync(string chave, CancellationToken cancellationToken) =>
            interno.ConsultarDefinitivoAsync(chave, cancellationToken);

        public Task<ObjetoArmazenado?> ConsultarEnvioAsync(string chave, CancellationToken cancellationToken) =>
            interno.ConsultarEnvioAsync(chave, cancellationToken);

        public Task<bool> LerEnvioAsync(string chave, string etag, Stream destino, CancellationToken cancellationToken) =>
            interno.LerEnvioAsync(chave, etag, destino, cancellationToken);

        public Task PromoverAsync(string chaveDeEnvio, string etag, string chaveDefinitiva, string contentType, string sha256, InicioEsperado? inicioConferido, CancellationToken cancellationToken) =>
            Task.FromException(falha);

        public Task RemoverEnvioAsync(string chave, string etag, CancellationToken cancellationToken) =>
            interno.RemoverEnvioAsync(chave, etag, cancellationToken);
    }

    private sealed class AvisosDoHandler : ILogger<VerificarArquivoHandler>
    {
        public List<string> Mensagens { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel == LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Mensagens.Add(formatter(state, exception));
    }

    private sealed class DiretorioDeTeste : IDisposable
    {
        public string Caminho { get; } = Directory.CreateDirectory(Path.Join(Path.GetTempPath(), $"verificador-teste-{Guid.NewGuid():N}")).FullName;

        public void Dispose() => Directory.Delete(Caminho, recursive: true);
    }

    // Os testes rodam em paralelo e o medidor tem o mesmo nome em todos. O Start do escutador reenvia, na thread que o
    // chama, os instrumentos que outros testes já criaram; por isso só vale o instrumento publicado enquanto esta
    // captura cria as suas métricas, nesta thread.
    private sealed class CapturaDosErros : IDisposable
    {
        private readonly MeterListener _escuta = new();
        private readonly int _threadDaCriacao = Environment.CurrentManagedThreadId;
        private bool _criandoAsMetricas;

        public CapturaDosErros()
        {
            _escuta.InstrumentPublished = (instrumento, escuta) =>
            {
                if (_criandoAsMetricas && instrumento.Name == "uniplus.verificador.erros" && Environment.CurrentManagedThreadId == _threadDaCriacao)
                {
                    escuta.EnableMeasurementEvents(instrumento);
                }
            };
            _escuta.SetMeasurementEventCallback<long>((_, _, etiquetas, _) =>
                Origens.Add((string)etiquetas.ToArray().Single(etiqueta => etiqueta.Key == "origem").Value!));
            _escuta.Start();
            Metricas = CriarAsMetricas();
        }

        public MetricasDoVerificador Metricas { get; }

        public List<string> Origens { get; } = [];

        private MetricasDoVerificador CriarAsMetricas()
        {
            _criandoAsMetricas = true;
            try
            {
                return new MetricasDoVerificador(TimeProvider.System);
            }
            finally
            {
                _criandoAsMetricas = false;
            }
        }

        public void Dispose()
        {
            _escuta.Dispose();
            Metricas.Dispose();
        }
    }
}
