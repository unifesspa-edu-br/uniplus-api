namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ManifestacoesDeInteresse;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ObterManifestacaoDeInteresseDaFaseQueryHandlerTests
{
    [Theory]
    [InlineData(ManifestacaoDeInteresse.UmaVez, "UMA_VEZ")]
    [InlineData(ManifestacaoDeInteresse.ConfirmaACadaChamada, "CONFIRMA_A_CADA_CHAMADA")]
    [InlineData(null, null)]
    public async Task Consultar_DeclaracaoPublicada_Devolve(ManifestacaoDeInteresse? declaracao, string? codigo)
    {
        CenarioDoPrazoDaManifestacao cenario = new(declaracao);
        (await ConsultarAsync(cenario)).Value!.ManifestacaoDeInteresse?.Codigo.Should().Be(codigo);
        cenario.ComPrazo(1, -5, 5);
        (await ConsultarAsync(cenario)).Value!.ManifestacaoDeInteresse?.Codigo.Should().Be(codigo);
    }

    [Theory]
    [InlineData(PermissaoSelecao.ManifestacoesDeInteresseConsultar)]
    [InlineData(PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo)]
    public async Task Consultar_ComUmaPermissao_Autoriza(PermissaoSelecao permissao)
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.Com(permissao);
        (await ConsultarAsync(cenario)).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Consultar_SemPermissao_Recusa()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.Com();
        (await ConsultarAsync(cenario)).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact]
    public async Task Consultar_UnidadeDaVersaoDiferenteDaConcessao_Recusa()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.Decidindo(new DecisoesDeAcessoDeTeste("betina.neves", PermissaoSelecao.ManifestacoesDeInteresseConsultar)
            .NaUnidade(PermissaoSelecao.ManifestacoesDeInteresseConsultar, UnidadesDeTeste.Ceps.OrigemId));
        (await ConsultarAsync(cenario, cenario.OutraFaseComChamadas.Id)).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact]
    public async Task Consultar_UnidadeMudouDepoisDaDecisao_RecusaPermissaoAnterior()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.Decidindo(new DecisoesDeAcessoDeTeste("betina.neves", PermissaoSelecao.ManifestacoesDeInteresseConsultar)
            .NaUnidade(PermissaoSelecao.ManifestacoesDeInteresseConsultar, UnidadesDeTeste.Ceps.OrigemId));
        IUnidadeDaFaseNaVersaoVigente fases = Substitute.For<IUnidadeDaFaseNaVersaoVigente>();
        fases.DaFaseAsync(cenario.ProcessoId, cenario.FaseComChamadas.Id, Arg.Any<CancellationToken>())
            .Returns(new UnidadeDaFase(cenario.FaseComChamadas.Id, UnidadesDeTeste.Ceps.OrigemId));
        (await AcessoAoProcesso.ExigirAlgumaNaFaseAsync(cenario.Verificador, fases, cenario.ProcessoId, cenario.FaseComChamadas.Id,
            [PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo], CancellationToken.None))
            .Should().Be(ResultadoDoAcesso.Permitido);
        cenario.PublicarTrocaDaUnidade();
        (await ConsultarAsync(cenario)).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }

    [Fact]
    public async Task Consultar_DeclaracaoAlteradaNoRascunho_DevolvePublicada()
    {
        CenarioDoPrazoDaManifestacao cenario = new(ManifestacaoDeInteresse.UmaVez);
        ProcessoSeletivo rascunho = ProcessoSeletivoConformeBuilder.Criar("Processo fictício");
        rascunho.DefinirManifestacaoDeInteresse("CONFIRMA_A_CADA_CHAMADA").IsSuccess.Should().BeTrue();
        cenario.Processos.ObterComConfiguracaoAsync(cenario.ProcessoId, Arg.Any<CancellationToken>()).Returns(rascunho);
        (await ConsultarAsync(cenario)).Value!.ManifestacaoDeInteresse!.Codigo.Should().Be("UMA_VEZ");
    }

    [Fact]
    public async Task Consultar_NovaVersaoPublicada_LeDeclaracaoVigente()
    {
        CenarioDoPrazoDaManifestacao cenario = new(null);
        (await ConsultarAsync(cenario)).Value!.ManifestacaoDeInteresse.Should().BeNull();
        cenario.PublicarDeclaracao(ManifestacaoDeInteresse.ConfirmaACadaChamada);
        (await ConsultarAsync(cenario)).Value!.ManifestacaoDeInteresse!.Codigo.Should().Be("CONFIRMA_A_CADA_CHAMADA");
    }

    [Fact]
    public async Task Consultar_FaseSemChamadas_Recusa()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        Result<ManifestacaoDeInteresseDaFaseDto> resultado = await ConsultarAsync(cenario, cenario.FaseSemChamadas.Id);
        resultado.Errors.Should().ContainSingle().Which.Error.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.FaseSemChamadas);
        resultado.Errors.Single().Error.Message.Should().Be("Esta fase não é organizada em chamadas. Defina ou consulte o prazo da manifestação de interesse na fase que faz as chamadas.");
    }

    private static Task<Result<ManifestacaoDeInteresseDaFaseDto>> ConsultarAsync(CenarioDoPrazoDaManifestacao cenario, Guid? fase = null) =>
        new ObterManifestacaoDeInteresseDaFaseQueryHandler(new(cenario.Configuracoes, cenario.Verificador, cenario.Relogio))
            .Handle(new(cenario.ProcessoId, fase ?? cenario.FaseComChamadas.Id), CancellationToken.None);
}
