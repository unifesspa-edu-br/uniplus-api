namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.HomologacaoDasInscricoes;

public sealed class ApuracaoDaRegraDeHomologacaoTests
{
    private static RegraDeHomologacaoDasInscricoes Regra() => RegraDeHomologacaoDasInscricoes.Declarar(null,
        [CondicoesDeHomologacaoParaTestes.Alternativa(CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2024, "PRIMEIRO")),
         CondicoesDeHomologacaoParaTestes.Alternativa(CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2025, "SEGUNDO")),
         CondicoesDeHomologacaoParaTestes.Alternativa(CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2026, "TERCEIRO"))]);

    private static EntradaDaCondicao Entrada(EvidenciaDoRetornoDoInep evidencia) => new(Ternario.Verdadeiro, evidencia);

    [Fact]
    public void Propor_RegraVazia_SugereDeferir()
    {
        PropostaDaInscricao proposta = ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), RegraDeHomologacaoDasInscricoes.Declarar(null, []), []);
        proposta.Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);
        proposta.TemCondicaoEmApuracao.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void Propor_ResultadoEmUmaDasTresEdicoes_SugereDeferir(int indice)
    {
        IReadOnlyList<EntradaDaCondicao>[] entradas = [ [Entrada(EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2024))],
            [Entrada(EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2025))], [Entrada(EvidenciaDoRetornoDoInep.EdicaoNaoIndicada(2026))] ];
        entradas[indice] = [Entrada(EvidenciaDoRetornoDoInep.ComResultado(2024 + indice))];
        PropostaDaInscricao proposta = ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), Regra(), entradas);
        proposta.Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);
        proposta.Alternativas.SelectMany(static alternativa => alternativa).Count(static avaliacao => avaliacao.Situacao == SituacaoDaCondicao.NaoCumprida).Should().Be(2);
    }

    [Fact]
    public void Propor_AlternativaCumpridaEOutraEmApuracao_SugereDeferirComPendencia()
    {
        PropostaDaInscricao proposta = ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), Regra(),
            [[Entrada(EvidenciaDoRetornoDoInep.ComResultado(2024))], [Entrada(EvidenciaDoRetornoDoInep.ConflitoPendente(2025))], [Entrada(EvidenciaDoRetornoDoInep.SemResultado(2026))]]);
        proposta.Sugestao.Should().Be(SugestaoDaHomologacao.Deferir);
        proposta.TemCondicaoEmApuracao.Should().BeTrue();
        proposta.MotivoDesfavoravelSugerido.Should().BeNull();
    }

    [Fact]
    public void Propor_TodasAlternativasNaoCumpridas_SugerePrimeiroMotivo()
    {
        PropostaDaInscricao proposta = ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), Regra(),
            [[Entrada(EvidenciaDoRetornoDoInep.SemResultado(2024))], [Entrada(EvidenciaDoRetornoDoInep.SemResultado(2025))], [Entrada(EvidenciaDoRetornoDoInep.SemResultado(2026))]]);
        proposta.Sugestao.Should().Be(SugestaoDaHomologacao.NaoDeferir);
        proposta.MotivoDesfavoravelSugerido.Should().Be("PRIMEIRO");
    }

    [Fact]
    public void Propor_AlternativasNaoCumpridasEEmApuracao_NaoSugereMotivo()
    {
        PropostaDaInscricao proposta = ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), Regra(),
            [[Entrada(EvidenciaDoRetornoDoInep.SemResultado(2024))], [Entrada(EvidenciaDoRetornoDoInep.ConflitoPendente(2025))], [Entrada(EvidenciaDoRetornoDoInep.SemResultado(2026))]]);
        proposta.Sugestao.Should().Be(SugestaoDaHomologacao.NaoDeferir);
        proposta.MotivoDesfavoravelSugerido.Should().BeNull();
        proposta.TemCondicaoEmApuracao.Should().BeTrue();
    }

    [Theory]
    [InlineData(true, true, SugestaoDaHomologacao.Deferir)]
    [InlineData(true, false, SugestaoDaHomologacao.NaoDeferir)]
    [InlineData(false, true, SugestaoDaHomologacao.NaoDeferir)]
    public void Propor_DuasCondicoesNaAlternativa_ExigeAmbasCumpridas(bool primeira, bool segunda, SugestaoDaHomologacao esperada)
    {
        RegraDeHomologacaoDasInscricoes regra = RegraDeHomologacaoDasInscricoes.Declarar(null,
            [CondicoesDeHomologacaoParaTestes.Alternativa(CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2024, "PRIMEIRO"),
                CondicoesDeHomologacaoParaTestes.ConfirmacaoDoInep(2025, "SEGUNDO"))]);
        EvidenciaDoRetornoDoInep a = primeira ? EvidenciaDoRetornoDoInep.ComResultado(2024) : EvidenciaDoRetornoDoInep.SemResultado(2024);
        EvidenciaDoRetornoDoInep b = segunda ? EvidenciaDoRetornoDoInep.ComResultado(2025) : EvidenciaDoRetornoDoInep.SemResultado(2025);
        ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), regra, [[Entrada(a), Entrada(b)]]).Sugestao.Should().Be(esperada);
    }

    [Fact]
    public void Propor_FormatoDivergente_Recusa()
    {
        Action alternativas = () => ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), Regra(), []);
        Action condicoes = () => ApuracaoDaRegraDeHomologacao.Propor(Guid.NewGuid(), Regra(), [[], [], []]);
        alternativas.Should().Throw<ArgumentException>();
        condicoes.Should().Throw<ArgumentException>();
    }
}
