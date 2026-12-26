namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DocumentosDoResultado;

using System.Collections.Concurrent;

using AwesomeAssertions;

using Unifesspa.UniPlus.ArquivosEnviados;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

using static CenarioDaGeracaoDoDocumento;
using static PedidoDeTeste;

public sealed class GeracaoDoDocumentoDoResultadoTests
{
    [Fact(DisplayName = "A geração marca a remoção, gera e grava um arquivo de cada vez, e o documento fica pronto")]
    public async Task Gerar_SemFalha_FicaProntoNaOrdem()
    {
        CenarioDaGeracaoDoDocumento cenario = new();

        await cenario.GerarAsync();

        string[] umAnexo = ["agendar", "salvar", "converter", "gravar", "agendar", "salvar", "planilha", "gravar"];
        cenario.Passos.Should().Equal([.. umAnexo, .. umAnexo]);
        cenario.Documento.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.Pronto);
        cenario.Documento.Arquivos.Select(static arquivo => (arquivo.Anexo, arquivo.Formato)).Should().Equal(
            (AnexoDoResultado.Classificacao, FormatoDeDocumento.Pdf), (AnexoDoResultado.Classificacao, FormatoDeDocumento.Ods),
            (AnexoDoResultado.ListaDeEspera, FormatoDeDocumento.Pdf), (AnexoDoResultado.ListaDeEspera, FormatoDeDocumento.Ods));
        cenario.Registrados.Select(static registro => registro.ObjectKey).Should().Equal(cenario.ChavesGravadas);
        cenario.RemocoesMarcadas.Should().BeEmpty();
    }

    [Fact(DisplayName = "Cada arquivo é registrado com o nome e o tipo de mídia do formato dele")]
    public async Task Gerar_PdfEPlanilha_RegistraNomeETipoDeMidia()
    {
        CenarioDaGeracaoDoDocumento cenario = new();

        await cenario.GerarAsync();

        cenario.Registrados.Select(static registro => (registro.NomeArquivo, registro.TipoDeMidia)).Should().Equal(
            ("classificacao.pdf", TiposDeMidiaDeArquivo.Pdf), ("classificacao.ods", TiposDeMidiaDeArquivo.Ods),
            ("lista-de-espera.pdf", TiposDeMidiaDeArquivo.Pdf), ("lista-de-espera.ods", TiposDeMidiaDeArquivo.Ods));
    }

    [Fact(DisplayName = "A origem monta os arquivos com os nomes decifrados e a lista de assinantes gravada no pedido")]
    public async Task Gerar_Montagem_RecebeNomesEAssinantesGravados()
    {
        CenarioDaGeracaoDoDocumento cenario = new();

        await cenario.GerarAsync();

        cenario.Origem.NomesRecebidos.Should().BeSameAs(NomesDecifrados);
        cenario.Origem.AssinantesRecebidos!.Posicoes.Should().Equal(OrigemDeTeste.Assinantes.Posicoes);
    }

    [Fact(DisplayName = "Nenhuma transação fica aberta enquanto um arquivo é gerado")]
    public async Task Gerar_DuranteAConversao_SemTransacao()
    {
        CenarioDaGeracaoDoDocumento cenario = new();

        await cenario.GerarAsync();

        cenario.Conversoes.Should().Be(Pdfs);
        cenario.HouveTransacaoNaConversao.Should().BeFalse();
    }

    [Fact(DisplayName = "Os arquivos de um documento são convertidos um por vez")]
    public async Task Gerar_VariosArquivos_UmaConversaoPorVez()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        ConversoesEmAberto emAberto = new();
        cenario.AntesDeTerminarAConversao = emAberto.IniciarAsync;

        await GerarTerminandoAsConversoesAsync(cenario, emAberto);

        emAberto.Maximo.Should().Be(1);
        cenario.Documento.Arquivos.Should().HaveCount(Arquivos);
    }

    [Theory(DisplayName = "O documento que já terminou não é gerado de novo nem muda")]
    [InlineData(SituacaoDoDocumentoDoResultado.Falhou)]
    [InlineData(SituacaoDoDocumentoDoResultado.Descartado)]
    [InlineData(SituacaoDoDocumentoDoResultado.Pronto)]
    public async Task Gerar_DocumentoTerminado_NaoFazNada(SituacaoDoDocumentoDoResultado situacao)
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        await TerminarAsync(cenario, situacao);
        cenario.Passos.Clear();

        await cenario.GerarAsync();

        cenario.Passos.Should().BeEmpty();
        cenario.Documento.Situacao.Should().Be(situacao);
    }

    [Fact(DisplayName = "O documento que não existe não tem efeito")]
    public async Task Gerar_DocumentoInexistente_NaoFazNada()
    {
        CenarioDaGeracaoDoDocumento cenario = new();

        await cenario.Geracao().GerarAsync(Guid.CreateVersion7(), CancellationToken.None);

        cenario.Passos.Should().BeEmpty();
        cenario.Documento.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.EmGeracao);
    }

    [Fact(DisplayName = "Dados que mudaram depois do pedido descartam o documento sem converter nada")]
    public async Task Gerar_DadosMudaramAntesDoInicio_Descarta()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.Origem.Resumo = "dados-que-mudaram";

        await cenario.GerarAsync();

        cenario.Documento.Situacao.Should().Be(SituacaoDoDocumentoDoResultado.Descartado);
        cenario.Passos.Should().BeEmpty();
    }

    [Fact(DisplayName = "Dados que mudaram durante a conversão descartam o documento, e os arquivos continuam marcados para apagar")]
    public async Task Gerar_DadosMudaramDuranteAConversao_Descarta()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConverter = (_, _) => cenario.Origem.Resumo = "dados-que-mudaram";

        await cenario.GerarAsync();

        ConferirTerminadoSemArquivos(cenario, SituacaoDoDocumentoDoResultado.Descartado);
    }

    [Fact(DisplayName = "Uma origem que deixou de ser atual durante a conversão descarta o documento, mesmo com os mesmos dados")]
    public async Task Gerar_OrigemDeixouDeSerAtual_Descarta()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConverter = (_, _) => cenario.Origem.Atual = false;

        await cenario.GerarAsync();

        ConferirTerminadoSemArquivos(cenario, SituacaoDoDocumentoDoResultado.Descartado);
    }

    [Fact(DisplayName = "Se falta a marcação de um arquivo, que pode ter sido apagado, o documento não fica pronto")]
    public async Task Gerar_FaltaAMarcacaoDeUmArquivo_TempoEsgotado()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConferirAsRemocoes = () => cenario.RemocoesMarcadas.RemoveAt(0);

        await cenario.GerarAsync();

        cenario.Documento.Falha.Should().Be(FalhaNaGeracaoDoDocumento.TempoEsgotado);
        cenario.Registrados.Should().BeEmpty();
        cenario.RemocoesMarcadas.Should().HaveCount(Arquivos - 1);
    }

    [Fact(DisplayName = "A remoção de cada arquivo é marcada para 24 horas depois do prazo da geração")]
    public async Task Gerar_FalhaNaConversao_MarcaARemocaoParaDepoisDoPrazo()
    {
        CenarioDaGeracaoDoDocumento cenario = new();
        cenario.AoConverter = static (_, _) => throw new InvalidOperationException();

        await cenario.GerarAsync();

        cenario.RemocoesMarcadas.Should().ContainSingle().Which.ApagarAPartirDe.Should().Be(PrazoAte.AddHours(24));
    }

    // As conversões só terminam depois que a geração devolve a execução: as que ela inicia juntas ficam abertas juntas.
    private static async Task GerarTerminandoAsConversoesAsync(CenarioDaGeracaoDoDocumento cenario, ConversoesEmAberto emAberto)
    {
        Task geracao = cenario.GerarAsync();
        while (!geracao.IsCompleted)
        {
            emAberto.TerminarUma();
            await Task.Yield();
        }

        await geracao;
    }

    private static async Task TerminarAsync(CenarioDaGeracaoDoDocumento cenario, SituacaoDoDocumentoDoResultado situacao)
    {
        if (situacao == SituacaoDoDocumentoDoResultado.Pronto)
            await cenario.GerarAsync();
        else if (situacao == SituacaoDoDocumentoDoResultado.Falhou)
            cenario.Documento.Falhar(FalhaNaGeracaoDoDocumento.ServicoIndisponivel);
        else
            cenario.Documento.Descartar();
    }

    /// <param name="marcados">Quantos arquivos a geração chegou a começar.</param>
    internal static void ConferirTerminadoSemArquivos(
        CenarioDaGeracaoDoDocumento cenario, SituacaoDoDocumentoDoResultado situacao, int marcados = Arquivos)
    {
        cenario.Documento.Situacao.Should().Be(situacao);
        cenario.Documento.Arquivos.Should().BeEmpty();
        cenario.Registrados.Should().BeEmpty();
        cenario.RemocoesMarcadas.Select(static marcada => marcada.ObjectKey).Should().HaveCount(marcados).And.Contain(cenario.ChavesGravadas);
    }

    private sealed class ConversoesEmAberto
    {
        private readonly ConcurrentQueue<TaskCompletionSource> _abertas = new();

        internal int Maximo { get; private set; }

        internal Task IniciarAsync()
        {
            TaskCompletionSource conversao = new();
            _abertas.Enqueue(conversao);
            Maximo = Math.Max(Maximo, _abertas.Count);
            return conversao.Task;
        }

        internal void TerminarUma()
        {
            if (_abertas.TryDequeue(out TaskCompletionSource? conversao))
                conversao.SetResult();
        }
    }
}
