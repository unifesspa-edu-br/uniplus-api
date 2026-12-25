namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.VotacaoNasBancas;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.VotacaoNasBancas;

using static ParecerFinalDeTeste;

public sealed class ParecerFinalInformadoTests
{
    private static IEnumerable<(string? Campo, string Codigo)> Resumo(IEnumerable<FieldError> recusas) =>
        recusas.Select(static recusa => (recusa.Field, recusa.Error.Code));

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void Recusas_SemFundamentacaoESemMotivo_PedeOsDois(string? fundamentacao)
    {
        ParecerFinalInformado informado = new(null, fundamentacao, null);

        Resumo(informado.Recusas(Motivos)).Should().Equal(
            ("fundamentacao", CodigosDeValidacao.Obrigatorio), ("motivoId", CodigosDeValidacao.Obrigatorio));
    }

    [Theory]
    [InlineData(2_000, false)]
    [InlineData(2_001, true)]
    public void Recusas_Fundamentacao_TemOLimiteDoTextoDoParecer(int caracteres, bool recusada)
    {
        IReadOnlyList<FieldError> recusas = Parecer(new string('a', caracteres)).Recusas(Motivos);

        Resumo(recusas).Should().Equal(recusada ? [("fundamentacao", CodigosDeValidacao.Tamanho)] : []);
    }

    [Fact]
    public void Recusas_FundamentacaoComCaractereInvisivel_Recusa() =>
        Resumo(Parecer("texto\u0007").Recusas(Motivos)).Should().Equal(("fundamentacao", CodigosDeValidacao.Formato));

    [Fact]
    public void Recusas_ItensDoEditalVazioLongoERepetido_ApontaCadaPosicao()
    {
        ParecerFinalInformado informado = Parecer(itensDoEdital: ["9.14", " ", new string('1', 21), "9.14"]);

        Resumo(informado.Recusas(Motivos)).Should().Equal(
            ("itensDoEdital[1]", CodigosDeValidacao.Obrigatorio),
            ("itensDoEdital[2]", CodigosDeValidacao.Tamanho),
            ("itensDoEdital[3]", ParecerDaBancaErrorCodes.ItemDoEditalRepetido));
    }

    [Fact]
    public void Recusas_ItensDoEdital_NaoTemLimiteDeQuantidade()
    {
        string[] itens = [.. Enumerable.Range(1, 1_000).Select(static numero => $"9.{numero}")];
        ParecerFinalInformado informado = Parecer(motivo: MotivoDesfavoravel, itensDoEdital: itens);

        informado.Recusas(Motivos).Should().BeEmpty();
        informado.EmClaro(Motivos, SentidoDoMotivo.Desfavoravel).Conteudo.ItensDoEdital.Should().Equal(itens);
    }

    [Fact]
    public void RecusasPeloSentido_ItensDoEditalNoResultadoFavoravel_Recusa()
    {
        ParecerFinalInformado informado = Parecer(itensDoEdital: ["9.14"]);

        informado.Recusas(Motivos).Should().BeEmpty();
        Resumo(informado.RecusasPeloSentido(Motivos, SentidoDoMotivo.Favoravel))
            .Should().Equal(("itensDoEdital", ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos));
    }

    [Fact]
    public void RecusasPeloSentido_ItensEMotivoDoSentidoContrario_SaemJuntos() =>
        Resumo(Parecer(motivo: MotivoDesfavoravel, itensDoEdital: ["9.14"]).RecusasPeloSentido(Motivos, SentidoDoMotivo.Favoravel))
            .Should().Equal(
                ("itensDoEdital", ParecerDaBancaErrorCodes.ItensDoEditalNaoAdmitidos),
                ("motivoId", ParecerDaBancaErrorCodes.MotivoInvalido));

    [Fact]
    public void Recusas_MotivoForaDoEdital_RecusaSoPorIsso()
    {
        ParecerFinalInformado informado = Parecer(motivo: Guid.CreateVersion7());

        Resumo(informado.Recusas(Motivos)).Should().Equal(("motivoId", ParecerDaBancaErrorCodes.MotivoInvalido));
        informado.RecusasPeloSentido(Motivos, SentidoDoMotivo.Desfavoravel).Should().BeEmpty();
    }

    [Theory]
    [InlineData(SentidoDoMotivo.Favoravel)]
    [InlineData(SentidoDoMotivo.Desfavoravel)]
    public void RecusasPeloSentido_MotivoDoSentidoContrarioAoApurado_Recusa(SentidoDoMotivo apurado)
    {
        Guid contrario = apurado == SentidoDoMotivo.Favoravel ? MotivoDesfavoravel : MotivoFavoravel;
        ParecerFinalInformado informado = Parecer(motivo: contrario);

        informado.Recusas(Motivos).Should().BeEmpty();
        Resumo(informado.RecusasPeloSentido(Motivos, apurado)).Should().Equal(("motivoId", ParecerDaBancaErrorCodes.MotivoInvalido));
    }

    [Theory]
    [InlineData(SentidoDoMotivo.Favoravel, true)]
    [InlineData(SentidoDoMotivo.Desfavoravel, false)]
    public void EmClaro_ResultadoEOSentidoApurado_ComMotivoETextoNosDoisSentidos(SentidoDoMotivo apurado, bool deferida)
    {
        Guid motivo = deferida ? MotivoFavoravel : MotivoDesfavoravel;

        string[] itens = deferida ? [] : [" 9.14 "];

        ParecerEmClaro claro = Parecer("  Fundamentação fictícia.  ", motivo, itens).EmClaro(Motivos, apurado);

        (claro.Conteudo.Deferida, claro.Conteudo.MotivoId, claro.Conteudo.Texto)
            .Should().Be((deferida, motivo, "Fundamentação fictícia."));
        claro.Conteudo.ItensDoEdital.Should().Equal(itens.Select(static item => item.Trim()));
        claro.Documentos.Should().BeEmpty();
        claro.Marcacoes.Marcacoes.Should().BeEmpty();
        claro.Marcacoes.RegistroId.Should().Be(claro.Conteudo.ParecerId);
    }

    [Fact]
    public void EmClaro_SemItensDoEdital_GuardaAListaVazia() =>
        new ParecerFinalInformado(MotivoFavoravel, "Texto.", null).EmClaro(Motivos, SentidoDoMotivo.Favoravel)
            .Conteudo.ItensDoEdital.Should().BeEmpty();

    [Fact]
    public void EmClaro_DeParecerRecusado_Falha() =>
        FluentActions.Invoking(() => Parecer(motivo: MotivoDesfavoravel).EmClaro(Motivos, SentidoDoMotivo.Favoravel))
            .Should().Throw<InvalidOperationException>();
}
