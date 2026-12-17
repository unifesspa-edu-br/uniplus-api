namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;

public sealed class RecusasDaRegraNaApuracaoTests
{
    private readonly CenarioDaApuracaoDaHomologacao _cenario = new();
    private const string Primeira = "fases[0].regraDeHomologacao.alternativas[0].condicoes[0].";
    private const string Segunda = "fases[0].regraDeHomologacao.alternativas[1].condicoes[0].";

    [Fact]
    public async Task Conferir_EnquadramentoEmCadaAlternativa_RecusaCadaCampo()
    {
        await PrepararAsync(comEnquadramento: true, comEtapa: true);

        Result<Guid?> resultado = RecusasDaRegraNaApuracao.Conferir(await _cenario.HomologacaoAsync());

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            (Primeira + "enquadramento", HomologacaoDasInscricoesErrorCodes.EnquadramentoAindaNaoApurado),
            (Segunda + "enquadramento", HomologacaoDasInscricoesErrorCodes.EnquadramentoAindaNaoApurado));
    }

    [Fact]
    public async Task Conferir_CondicoesDoInepSemEtapa_RecusaCadaCampo()
    {
        await PrepararAsync(comEnquadramento: false, comEtapa: false);

        Result<Guid?> resultado = RecusasDaRegraNaApuracao.Conferir(await _cenario.HomologacaoAsync());

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            (Primeira + "tipo", HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem),
            (Segunda + "tipo", HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem));
    }

    [Fact]
    public async Task Conferir_EnquadramentosESemEtapa_AcumulaRecusasNaOrdem()
    {
        await PrepararAsync(comEnquadramento: true, comEtapa: false);

        Result<Guid?> resultado = RecusasDaRegraNaApuracao.Conferir(await _cenario.HomologacaoAsync());

        resultado.Errors.Select(e => (e.Field, e.Error.Code)).Should().Equal(
            (Primeira + "enquadramento", HomologacaoDasInscricoesErrorCodes.EnquadramentoAindaNaoApurado),
            (Segunda + "enquadramento", HomologacaoDasInscricoesErrorCodes.EnquadramentoAindaNaoApurado),
            (Primeira + "tipo", HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem),
            (Segunda + "tipo", HomologacaoDasInscricoesErrorCodes.ConfirmacaoDoInepSemNotaDoEnem));
    }

    [Fact]
    public async Task Conferir_CondicoesDoInepComEtapa_RetornaIdDaEtapa()
    {
        await PrepararAsync(comEnquadramento: false, comEtapa: true);

        Result<Guid?> resultado = RecusasDaRegraNaApuracao.Conferir(await _cenario.HomologacaoAsync());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().Be(_cenario.Etapa!.Id);
    }

    [Fact]
    public async Task Conferir_RegraSemCondicoes_RetornaSucessoSemEtapa()
    {
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(), [_cenario.Preliminar]);

        Result<Guid?> resultado = RecusasDaRegraNaApuracao.Conferir(await _cenario.HomologacaoAsync());

        resultado.IsSuccess.Should().BeTrue();
        resultado.Value.Should().BeNull();
    }

    private async Task PrepararAsync(bool comEnquadramento, bool comEtapa)
    {
        AlternativaDeCondicoes primeira = CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2024, comEnquadramento));
        AlternativaDeCondicoes segunda = CenarioDaApuracaoDaHomologacao.Alternativa(CenarioDaApuracaoDaHomologacao.Condicao(2025, comEnquadramento));
        await _cenario.PrepararAsync(CenarioDaApuracaoDaHomologacao.Regra(primeira, segunda), [_cenario.Preliminar], comEtapa);
    }
}
