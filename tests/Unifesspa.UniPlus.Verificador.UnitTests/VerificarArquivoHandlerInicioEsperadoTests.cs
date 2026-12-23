namespace Unifesspa.UniPlus.Verificador.UnitTests;

using System.Security.Cryptography;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Verificador.Armazenamento;
using Unifesspa.UniPlus.Verificador.Contratos;

using Wolverine;

/// <summary>A comparação do começo do arquivo enviado com o arquivo original que o pedido descreve.</summary>
public sealed class VerificarArquivoHandlerInicioEsperadoTests
{
    // Maior que um bloco de leitura, para o resumo ser calculado em mais de uma parte.
    private static readonly byte[] Original = [.. Cenario.Fixture("sem-senha.pdf"), .. Enumerable.Range(0, 200_000).Select(i => (byte)(i % 251))];

    private static readonly byte[] Acrescimo = "\nacrescimo"u8.ToArray();

    [Fact(DisplayName = "O original intacto seguido de um acréscimo é verificado, comparado e promovido")]
    public async Task Verificar_OriginalComAcrescimo_VerificaEMarcaComoComparado()
    {
        ArmazenamentoFalso armazenamento = ComEnvio([.. Original, .. Acrescimo]);
        ClamdFalso clamd = new();

        ResultadoDaVerificacaoDeArquivo resultado = await VerificarAsync(armazenamento, clamd, PedidoComOriginal());

        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.Verificado);
        resultado.InicioConferido.Should().BeTrue();
        resultado.HashSha256.Should().Be(Resumo(armazenamento.Conteudo));
        armazenamento.InicioPromovido.Should().Be(EsperadoDe(Original));
        armazenamento.ConteudoPromovido.Should().Equal(armazenamento.Conteudo);
        clamd.PrimeiroByteLido.Should().Be(Original[0]);
    }

    [Fact(DisplayName = "O original sem nada acrescentado é recusado sem antivírus nem gravação")]
    public async Task Verificar_ArquivoIdenticoAoOriginal_RecusaPorFaltaDeAcrescimo() =>
        await AssertRecusaAsync(Original, PedidoComOriginal(), MotivoDaRecusa.OriginalSemAcrescimo);

    [Fact(DisplayName = "Arquivo menor que o original é recusado como diferente do original")]
    public async Task Verificar_ArquivoMenorQueOOriginal_RecusaComoDiferente() =>
        await AssertRecusaAsync(Original[..^1], PedidoComOriginal(), MotivoDaRecusa.OriginalNaoCorresponde);

    [Fact(DisplayName = "Arquivo do mesmo tamanho do original e com outro conteúdo é recusado como diferente")]
    public async Task Verificar_MesmoTamanhoEOutroConteudo_RecusaComoDiferente() =>
        await AssertRecusaAsync(ComByteTrocado(Original, Original.Length / 2), PedidoComOriginal(), MotivoDaRecusa.OriginalNaoCorresponde);

    [Theory(DisplayName = "Um byte trocado no começo, no meio ou no fim do original recusa, mesmo com acréscimo")]
    [InlineData(9)]
    [InlineData(100_000)]
    [InlineData(-1)]
    public async Task Verificar_OriginalComUmByteTrocado_RecusaComoDiferente(int posicao)
    {
        byte[] alterado = ComByteTrocado(Original, posicao < 0 ? Original.Length - 1 : posicao);

        await AssertRecusaAsync([.. alterado, .. Acrescimo], PedidoComOriginal(), MotivoDaRecusa.OriginalNaoCorresponde);
    }

    [Fact(DisplayName = "Pedido sem original esperado é verificado sem comparação")]
    public async Task Verificar_PedidoSemOriginal_VerificaSemMarcarComparacao()
    {
        ArmazenamentoFalso armazenamento = ComEnvio(Original);

        ResultadoDaVerificacaoDeArquivo resultado = await VerificarAsync(armazenamento, new ClamdFalso(), Cenario.Pedido());

        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.Verificado);
        resultado.InicioConferido.Should().BeFalse();
        armazenamento.InicioPromovido.Should().BeNull();
    }

    public static TheoryData<byte[], FormatoDoArquivo, long, MotivoDaRecusa> RecusasAnterioresAComparacao => new()
    {
        { Original, FormatoDoArquivo.Png, 1024, MotivoDaRecusa.TamanhoExcedido },
        { Cenario.Fixture("senha-de-abertura.pdf"), FormatoDoArquivo.Png, 20L * 1024 * 1024, MotivoDaRecusa.FormatoNaoCorresponde },
        { Cenario.Fixture("senha-de-abertura.pdf"), FormatoDoArquivo.Pdf, 20L * 1024 * 1024, MotivoDaRecusa.PdfComSenha },
    };

    [Theory(DisplayName = "Tamanho, formato e senha recusam antes da comparação com o original")]
    [MemberData(nameof(RecusasAnterioresAComparacao))]
    public async Task Verificar_RecusaAnteriorAComparacao_Prevalece(byte[] conteudo, FormatoDoArquivo formato, long maximo, MotivoDaRecusa esperado)
    {
        PedidoDeVerificacaoDeArquivo pedido = Cenario.Pedido(formato, maximo) with { InicioEsperado = EsperadoDe(Original) };

        await AssertRecusaAsync(conteudo, pedido, esperado);
    }

    [Fact(DisplayName = "Entrega repetida com o mesmo original gravado devolve comparado, sem reler o arquivo")]
    public async Task Verificar_EntregaRepetidaComOMesmoOriginal_DevolveComparado()
    {
        ArmazenamentoFalso armazenamento = JaPromovido(EsperadoDe(Original));

        ResultadoDaVerificacaoDeArquivo resultado = await VerificarAsync(armazenamento, new ClamdFalso(), PedidoComOriginal());

        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.Verificado);
        resultado.InicioConferido.Should().BeTrue();
        armazenamento.Leituras.Should().Be(0);
        armazenamento.Promocoes.Should().Be(0);
    }

    public static TheoryData<InicioEsperado?> GravadosQueNaoServem => new()
    {
        (InicioEsperado?)null,
        EsperadoDe(Original) with { TamanhoBytes = 1 },
        EsperadoDe(Original) with { HashSha256 = new string('0', 64) },
    };

    [Theory(DisplayName = "Entrega repetida sem o original gravado, ou com outro, devolve verificado sem comparação")]
    [MemberData(nameof(GravadosQueNaoServem))]
    public async Task Verificar_EntregaRepetidaSemOMesmoOriginal_DevolveNaoComparado(InicioEsperado? gravado)
    {
        ResultadoDaVerificacaoDeArquivo resultado = await VerificarAsync(JaPromovido(gravado), new ClamdFalso(), PedidoComOriginal());

        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.Verificado);
        resultado.InicioConferido.Should().BeFalse();
    }

    [Fact(DisplayName = "Entrega repetida de pedido sem original esperado não se diz comparada")]
    public async Task Verificar_EntregaRepetidaSemPedirComparacao_DevolveNaoComparado()
    {
        ResultadoDaVerificacaoDeArquivo resultado = await VerificarAsync(JaPromovido(EsperadoDe(Original)), new ClamdFalso(), Cenario.Pedido());

        resultado.InicioConferido.Should().BeFalse();
    }

    [Fact(DisplayName = "Original esperado bem formado passa pela conferência do pedido e publica o resultado comparado")]
    public async Task Handle_OriginalBemFormado_PublicaResultadoComparado()
    {
        IMessageBus bus = Substitute.For<IMessageBus>();
        IDestinationEndpoint endpoint = Substitute.For<IDestinationEndpoint>();
        bus.EndpointFor(FilasDaVerificacao.Resultados).Returns(endpoint);

        await Cenario.Handler(ComEnvio([.. Original, .. Acrescimo]), new ClamdFalso()).Handle(PedidoComOriginal(), bus, CancellationToken.None);

        await endpoint.Received(1).SendAsync(Arg.Is<ResultadoDaVerificacaoDeArquivo>(r => r.InicioConferido));
    }

    public static TheoryData<long, string?> OriginaisMalformados => new()
    {
        { 0, new string('a', 64) },
        { -1, new string('a', 64) },
        { 10, null },
        { 10, new string('a', 63) },
        { 10, new string('A', 64) },
        { 10, new string('g', 64) },
    };

    [Theory(DisplayName = "Original esperado malformado é defeito do pedido e não publica nada")]
    [MemberData(nameof(OriginaisMalformados))]
    public async Task Handle_OriginalMalformado_NaoPublica(long tamanho, string? resumo)
    {
        IMessageBus bus = Substitute.For<IMessageBus>();
        ArmazenamentoFalso armazenamento = ComEnvio(Original);
        PedidoDeVerificacaoDeArquivo pedido = Cenario.Pedido() with { InicioEsperado = new InicioEsperado(tamanho, resumo!) };

        Func<Task> acao = () => Cenario.Handler(armazenamento, new ClamdFalso()).Handle(pedido, bus, CancellationToken.None);

        await acao.Should().ThrowAsync<InvalidOperationException>();
        armazenamento.Leituras.Should().Be(0);
        bus.DidNotReceive().EndpointFor(Arg.Any<string>());
    }

    private static async Task AssertRecusaAsync(byte[] conteudo, PedidoDeVerificacaoDeArquivo pedido, MotivoDaRecusa esperado)
    {
        ArmazenamentoFalso armazenamento = ComEnvio(conteudo);
        ClamdFalso clamd = new();

        ResultadoDaVerificacaoDeArquivo resultado = await VerificarAsync(armazenamento, clamd, pedido);

        resultado.Veredicto.Should().Be(VeredictoDaVerificacao.Recusado);
        resultado.Motivo.Should().Be(esperado);
        resultado.InicioConferido.Should().BeFalse();
        armazenamento.Promocoes.Should().Be(0);
        clamd.Verificacoes.Should().Be(0);
    }

    private static Task<ResultadoDaVerificacaoDeArquivo> VerificarAsync(
        ArmazenamentoFalso armazenamento,
        ClamdFalso clamd,
        PedidoDeVerificacaoDeArquivo pedido) =>
        Cenario.Handler(armazenamento, clamd).Verificar(pedido, CancellationToken.None);

    private static ArmazenamentoFalso ComEnvio(byte[] conteudo) =>
        new() { Envio = Cenario.EnvioComETag(Cenario.ETag, conteudo.Length), Conteudo = conteudo };

    private static ArmazenamentoFalso JaPromovido(InicioEsperado? gravado) =>
        new() { Definitivo = new ObjetoArmazenado("\"d\"", Original.Length + 1, "abc123", Cenario.ETag, gravado) };

    private static PedidoDeVerificacaoDeArquivo PedidoComOriginal() => Cenario.Pedido() with { InicioEsperado = EsperadoDe(Original) };

    private static InicioEsperado EsperadoDe(byte[] original) => new(original.Length, Resumo(original));

    private static string Resumo(byte[] conteudo) => Convert.ToHexStringLower(SHA256.HashData(conteudo));

    private static byte[] ComByteTrocado(byte[] conteudo, int posicao)
    {
        byte[] alterado = [.. conteudo];
        alterado[posicao] ^= 0xFF;
        return alterado;
    }
}
