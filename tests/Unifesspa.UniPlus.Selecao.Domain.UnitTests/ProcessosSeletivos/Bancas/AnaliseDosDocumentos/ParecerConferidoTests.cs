namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using static ParecerDeTeste;

public sealed class ParecerConferidoTests
{
    private static readonly string TextoLongo = new('a', 2_001);

    private static readonly ParecerInformado ComTodosOsDefeitos = new(
        IdDesconhecido,
        TextoLongo,
        [
            new(null, null, null, null, null, Emissao, Vencimento),
            new(IdDesconhecido, "TALVEZ", null, null, null, Emissao, null),
            new(Primeiro.ItemId, "NAO_ACEITO", MotivoFavoravelId, TextoLongo, ["9.14", "9.14", new string('9', 21)], Emissao, Vencimento),
            new(Primeiro.ItemId, "NAO_ACEITO", null, null, null, null, null),
            new(Segundo.ItemId, "ACEITO", null, "a\u0007b", null, null, null),
        ],
        [new("laudo_presente", "SIM"), new(ArquivoLegivel, "ATENDIDO"), new(ArquivoLegivel, null), new(null, "ATENDIDO")]);

    private static readonly (string? Campo, string Codigo)[] TodasAsRecusas =
    [
        ("itens[0].itemId", CodigosDeValidacao.Obrigatorio),
        ("itens[0].resultado", CodigosDeValidacao.Obrigatorio),
        ("itens[1].itemId", ParecerDaBancaErrorCodes.ItemDesconhecido),
        ("itens[1].resultado", ParecerDaBancaErrorCodes.ResultadoInvalido),
        ("itens[2].motivoId", ParecerDaBancaErrorCodes.MotivoInvalido),
        ("itens[2].texto", CodigosDeValidacao.Tamanho),
        ("itens[2].itensDoEdital[1]", ParecerDaBancaErrorCodes.ItemDoEditalRepetido),
        ("itens[2].itensDoEdital[2]", CodigosDeValidacao.Tamanho),
        ("itens[2].dataDeEmissao", ParecerDaBancaErrorCodes.DataNaoExigida),
        ("itens[2].dataDeVencimento", ParecerDaBancaErrorCodes.DataNaoExigida),
        ("itens[3].itemId", ParecerDaBancaErrorCodes.ItemRepetido),
        ("itens[3].motivoId", CodigosDeValidacao.Obrigatorio),
        ("itens[3].texto", CodigosDeValidacao.Obrigatorio),
        ("itens[4]", ParecerDaBancaErrorCodes.ItemAceitoComFundamentacao),
        ("itens[4].texto", CodigosDeValidacao.Formato),
        ("itens[4].dataDeEmissao", CodigosDeValidacao.Obrigatorio),
        ("itens[4].dataDeVencimento", CodigosDeValidacao.Obrigatorio),
        ("itens", ParecerDaBancaErrorCodes.ItemSemDecisao),
        ("itens", ParecerDaBancaErrorCodes.ItemSemAcesso),
        ("motivoFavoravelId", ParecerDaBancaErrorCodes.MotivoInvalido),
        ("motivoFavoravelId", ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida),
        ("textoDoAceite", CodigosDeValidacao.Tamanho),
        ("textoDoAceite", ParecerDaBancaErrorCodes.AceiteComExigenciaNaoAtendida),
        ("marcacoes[0].chave", ConferenciaDaBancaErrorCodes.MarcacaoNaoSeAplica),
        ("marcacoes[0].resposta", ConferenciaDaBancaErrorCodes.RespostaInvalida),
        ("marcacoes[2].chave", ConferenciaDaBancaErrorCodes.MarcacaoRepetida),
        ("marcacoes[2].resposta", CodigosDeValidacao.Obrigatorio),
        ("marcacoes[3].chave", CodigosDeValidacao.Obrigatorio),
        ("marcacoes", ConferenciaDaBancaErrorCodes.ItemSemMarcacao),
    ];

    [Fact]
    public void Conferir_ParecerComTodosOsDefeitos_DevolveTodasAsRecusasNaOrdem() =>
        Recusas(Conferir(ComTodosOsDefeitos, Terceiro.ItemId)).Should().Equal(TodasAsRecusas);

    [Fact]
    public void Conferir_TudoAceito_DefereComOMotivoEOTextoDoAceite()
    {
        ParecerConferido parecer = Conferir(TudoAceito() with { TextoDoAceite = "  Os documentos atendem ao edital.\n" }).Value!;

        parecer.Deferida.Should().BeTrue();
        parecer.MotivoFavoravelId.Should().Be(MotivoFavoravelId);
        parecer.TextoDoAceite.Should().Be("Os documentos atendem ao edital.");
        parecer.Itens.Should().OnlyContain(decisao => decisao.Resultado == ResultadoDoItemDoParecer.Aceito && decisao.Texto == null);
    }

    [Fact]
    public void Conferir_ObrigatorioNaoAceito_IndefereEGuardaAFundamentacao()
    {
        ParecerConferido parecer = Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro) with { ItensDoEdital = [" 9.14 ", "10.2"] })).Value!;

        parecer.Deferida.Should().BeFalse();
        parecer.TextoDoAceite.Should().BeNull();
        parecer.Itens[0].MotivoId.Should().Be(MotivoDesfavoravelId);
        parecer.Itens[0].Texto.Should().Be("A declaração não está assinada.");
        parecer.Itens[0].ItensDoEdital.Should().Equal("9.14", "10.2");
    }

    [Fact]
    public void Conferir_DecisoesForaDaOrdem_GuardaNaOrdemDoCadastro() =>
        Conferir(TudoAceito() with { Itens = [Aceito(Terceiro), Aceito(Primeiro), Aceito(Segundo)] }).Value!
            .Itens.Select(static decisao => decisao.Item).Should().Equal(Primeiro, Segundo, Terceiro);

    [Fact]
    public void Conferir_ConferenciaNaoAtendida_NaoMudaOResultado()
    {
        MarcacaoInformada[] marcacoes = [new(DocumentoAssinado, "NAO_ATENDIDO"), new(ArquivoLegivel, "NAO_ATENDIDO")];

        ParecerConferido parecer = Conferir(TudoAceito() with { Marcacoes = marcacoes }).Value!;

        parecer.Deferida.Should().BeTrue();
        parecer.Marcacoes.Should().Equal(
            new MarcacaoConferida(ArquivoLegivel, RespostaDaConferencia.NaoAtendido),
            new MarcacaoConferida(DocumentoAssinado, RespostaDaConferencia.NaoAtendido));
    }

    // As duas exigências usam o mesmo arquivo: o comprovante já traz cada uma com ele, e o parecer só vê que há arquivo.
    [Fact]
    public void Conferir_MesmoArquivoEmDuasExigencias_AceitaDecisoesDiferentes()
    {
        ParecerConferido parecer = Conferir(ComPrimeiroNaoAceito(NaoAceito(Primeiro))).Value!;

        parecer.Itens.Select(static decisao => (decisao.Item.Apresentado, decisao.Resultado)).Take(2).Should().Equal(
            (true, ResultadoDoItemDoParecer.NaoAceito), (true, ResultadoDoItemDoParecer.Aceito));
    }

    [Fact]
    public void Conferir_ObrigatorioNaoApresentado_PodeSerAceito()
    {
        DocumentoExigido documento = AnaliseDeTeste.Documento();
        ItensDaAnalise analise = AnaliseDeTeste.Analise([AnaliseDeTeste.RegraDe(documento)], AnaliseDeTeste.NaoEnviada(documento));

        ParecerConferido parecer = Conferir(analise, TudoAceito() with { Itens = [Aceito(analise.ADecidir[0])] }).Value!;

        parecer.Itens.Should().ContainSingle().Which.Item.Apresentado.Should().BeFalse();
        parecer.Deferida.Should().BeTrue();
    }

    [Fact]
    public void Conferir_CadastroSemDocumentoADecidir_NuncaDefere()
    {
        ItensDaAnalise semItens = AnaliseDeTeste.Analise([]);

        Result<ParecerConferido> resultado = Conferir(semItens, TudoAceito() with { Itens = [] });

        resultado.IsFailure.Should().BeTrue();
        Recusas(resultado).Should().Equal((null, AvaliacaoDaConvocacaoErrorCodes.SemItemADecidir));
    }
}
