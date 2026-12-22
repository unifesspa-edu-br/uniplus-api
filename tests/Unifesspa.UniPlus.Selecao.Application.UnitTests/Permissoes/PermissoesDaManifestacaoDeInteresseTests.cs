namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Permissoes;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Catalogo;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Authorization.Decisao;
using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

public sealed class PermissoesDaManifestacaoDeInteresseTests
{
    private readonly IVerificadorDeAcesso _verificador = Substitute.For<IVerificadorDeAcesso>();
    private readonly IUnidadeDaFaseNaVersaoVigente _fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
    private readonly Guid _processoId = Guid.CreateVersion7();
    private readonly Guid _faseId = Guid.CreateVersion7();

    [Theory(DisplayName = "As permissões da manifestação de interesse valem na unidade da fase e protegem como dado interno")]
    [InlineData(PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo, 32, "selecao:manifestacoes-de-interesse:definir-prazo")]
    [InlineData(PermissaoSelecao.ManifestacoesDeInteresseConsultar, 33, "selecao:manifestacoes-de-interesse:consultar")]
    public void Catalogo_PermissaoDaManifestacao_ExigeUnidade(PermissaoSelecao permissao, int valor, string codigo)
    {
        DefinicaoDePermissao definicao = CatalogoDePermissoes<PermissaoSelecao>.Obter(permissao);

        ((int)permissao).Should().Be(valor);
        definicao.Codigo.Should().Be(codigo);
        definicao.Requisito.Sensibilidade.Should().Be(ClassificacaoDeProtecao.Interno);
        definicao.Requisito.EscopoContextoObrigatorio.Should().Equal(CamposDeContexto.UnidadeProprietariaId);
        definicao.Requisito.VerificacoesDeContexto.Should().BeEmpty();
        definicao.Natureza.Should().Be(NaturezaDoItem.Nenhuma);
        definicao.Descricao.Should().Contain("unidade responsável pela fase");
    }

    [Theory(DisplayName = "A decisão é tomada na unidade da fase, com o processo e a fase, e o desfecho é preservado")]
    [InlineData(ResultadoDoAcesso.Permitido)]
    [InlineData(ResultadoDoAcesso.Negado)]
    [InlineData(ResultadoDoAcesso.Impedido)]
    [InlineData(ResultadoDoAcesso.IdentidadeIncompleta)]
    public async Task ExigirNaFase_DecideNaUnidadeDaFase(ResultadoDoAcesso desfecho)
    {
        Guid unidadeDaFase = Guid.CreateVersion7();
        _fases.DaFaseAsync(_processoId, _faseId, Arg.Any<CancellationToken>()).Returns(new UnidadeDaFase(_faseId, unidadeDaFase));
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(desfecho);

        ResultadoDoAcesso resultado = await ExigirDefinirPrazoAsync();

        resultado.Should().Be(desfecho);
        await _verificador.Received(1).ExigirAsync(
            PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo.Requisito,
            Arg.Is<ResourceContext?>(r => r!.UnidadeProprietariaId == unidadeDaFase && r.ProcessoId == _processoId && r.ResourceId == _faseId),
            Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A fase que a versão vigente não resolve é negada sem consultar o ponto de decisão")]
    public async Task ExigirNaFase_FaseNaoResolvida_Nega()
    {
        _fases.DaFaseAsync(_processoId, _faseId, Arg.Any<CancellationToken>()).Returns((UnidadeDaFase?)null);
        _verificador.ExigirAsync(default!, default, default).ReturnsForAnyArgs(ResultadoDoAcesso.Permitido);

        ResultadoDoAcesso resultado = await ExigirDefinirPrazoAsync();

        resultado.Should().Be(ResultadoDoAcesso.Negado);
        await _verificador.DidNotReceiveWithAnyArgs().ExigirAsync(default!, default, default);
    }

    private Task<ResultadoDoAcesso> ExigirDefinirPrazoAsync() => AcessoAoProcesso.ExigirNaFaseAsync(
        _verificador, _fases, _processoId, _faseId, PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo, CancellationToken.None);
}
