namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>
/// A permissão que o bloqueio do rascunho reconfere sob a trava: a de configurar para salvar e excluir, e a que o chamador
/// informar, como a de publicar, na unidade que o rascunho tem agora.
/// </summary>
public sealed class BloqueioDoRascunhoComPermissaoTests
{
    [Fact(DisplayName = "O bloqueio sem permissão informada reconfere a de configurar")]
    public async Task SemPermissaoInformada_ReconferePermissaoDeConfigurar()
    {
        CenarioDoRascunho cenario = new();
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<RascunhoDeProcessoSeletivo> bloqueado = await cenario.Bloqueio
            .BloquearEConferirAsync(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho), CancellationToken.None);

        bloqueado.IsSuccess.Should().BeTrue();
        await cenario.Verificador.Received(1).ExigirAsync(PermissaoSelecao.ProcessosConfigurar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
        await cenario.Verificador.DidNotReceive().ExigirAsync(PermissaoSelecao.ProcessosPublicar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "O bloqueio reconfere a permissão informada na unidade atual do rascunho")]
    public async Task ComPermissaoInformada_ReconfereEssaPermissao()
    {
        CenarioDoRascunho cenario = new();
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<RascunhoDeProcessoSeletivo> bloqueado = await cenario.Bloqueio
            .BloquearEConferirAsync(rascunho.Id, CenarioDoRascunho.Precondicao(rascunho), PermissaoSelecao.ProcessosPublicar, CancellationToken.None);

        bloqueado.IsSuccess.Should().BeTrue();
        await cenario.Verificador.Received(1).ExigirAsync(
            PermissaoSelecao.ProcessosPublicar.Requisito,
            Arg.Is<ResourceContext?>(resource => resource!.UnidadeProprietariaId == CenarioDoRascunho.Ceps.Id && resource.ProcessoId == rascunho.Id),
            Arg.Any<CancellationToken>());
        await cenario.Verificador.DidNotReceive().ExigirAsync(PermissaoSelecao.ProcessosConfigurar.Requisito, Arg.Any<ResourceContext?>(), Arg.Any<CancellationToken>());
    }

    [Fact(DisplayName = "A permissão negada na unidade atual recusa com o 404 antes da revisão")]
    public async Task PermissaoNegada_RecusaAntesDaRevisao()
    {
        CenarioDoRascunho cenario = new CenarioDoRascunho().NaoPodeConfigurarEm(CenarioDoRascunho.Ceps);
        RascunhoDeProcessoSeletivo rascunho = cenario.ExisteUmRascunhoNaRevisao1(CenarioDoRascunho.Ceps);

        Result<RascunhoDeProcessoSeletivo> bloqueado = await cenario.Bloqueio.BloquearEConferirAsync(
            rascunho.Id, Unifesspa.UniPlus.Selecao.Domain.ValueObjects.PrecondicaoIfMatch.DeTags(["\"revisao-velha\""]), PermissaoSelecao.ProcessosPublicar, CancellationToken.None);

        bloqueado.Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");
    }
}
