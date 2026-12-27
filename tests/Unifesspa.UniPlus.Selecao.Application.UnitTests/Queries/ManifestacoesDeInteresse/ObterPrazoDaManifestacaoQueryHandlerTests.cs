namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ManifestacoesDeInteresse;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ObterPrazoDaManifestacaoQueryHandlerTests
{
    [Fact(DisplayName = "A consulta devolve o prazo atual da chamada")]
    public async Task Consultar_ComPrazo_Devolve()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        PrazoDaManifestacaoDeInteresse prazo = cenario.ComPrazo(1, -5, 5);

        (await ConsultarAsync(cenario, 1)).Value.Should().Be(new PrazoDaManifestacaoDto(1, prazo.Inicio, prazo.Fim, prazo.DefinidoEm));
    }

    [Fact(DisplayName = "O prazo registrado continua visível depois da retificação que retira a declaração")]
    public async Task Consultar_DeclaracaoRetirada_Devolve()
    {
        CenarioDoPrazoDaManifestacao cenario = new(declaracao: null);
        cenario.ComPrazo(1, -5, 5);

        (await ConsultarAsync(cenario, 1)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "A outra fase em chamadas não lê o prazo da chamada, que para ela não tem prazo")]
    public async Task Consultar_PrazoDeOutraFase_NaoEncontrado()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, 5);

        (await ConsultarAsync(cenario, 1, cenario.OutraFaseComChamadas.Id)).Error!.Code
            .Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoNaoEncontrado);
    }

    [Fact(DisplayName = "A chamada sem prazo responde o código próprio")]
    public async Task Consultar_SemPrazo_NaoEncontrado() =>
        (await ConsultarAsync(new(), 1)).Error!.Code.Should().Be(ManifestacaoDeInteresseErrorCodes.PrazoNaoEncontrado);

    [Fact(DisplayName = "A fase sem chamadas e o número inválido são recusados juntos, sem ler o prazo")]
    public async Task Consultar_FaseSemChamadasENumeroInvalido_RecusaSemLer()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, 5);

        Result<PrazoDaManifestacaoDto> resultado = await ConsultarAsync(cenario, 0, cenario.FaseSemChamadas.Id);

        resultado.Errors.Select(static recusa => (recusa.Field, recusa.Error.Code)).Should().Equal(
            (null, ManifestacaoDeInteresseErrorCodes.FaseSemChamadas),
            ("numero", CadastroDeReservaErrorCodes.NumeroDaChamadaInvalido));
        await cenario.Prazos.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default!, default);
    }

    [Theory(DisplayName = "Quem consulta as manifestações e quem define o prazo leem o prazo")]
    [InlineData(PermissaoSelecao.ManifestacoesDeInteresseConsultar)]
    [InlineData(PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo)]
    public async Task Consultar_ComUmaDasDuasPermissoes_Le(PermissaoSelecao permissao)
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, 5);
        cenario.Com(permissao);

        (await ConsultarAsync(cenario, 1)).IsSuccess.Should().BeTrue();
    }

    [Fact(DisplayName = "O acesso é conferido de novo na unidade da versão lida, e a recusa sai sem ler o prazo")]
    public async Task Consultar_AcessoRecusado_NaoLe()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, 5);
        cenario.Com();

        (await ConsultarAsync(cenario, 1)).Error!.Code.Should().Be("ProcessoSeletivo.NaoEncontrado");

        await cenario.Verificador.Received(2).AvaliarAsync(Arg.Any<PermissionRequirement>(),
            Arg.Is<ResourceContext?>(contexto => contexto!.UnidadeProprietariaId == UnidadesDeTeste.Ceps.OrigemId), Arg.Any<CancellationToken>());
        await cenario.Prazos.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default!, default);
    }

    [Fact(DisplayName = "Quem está inscrito no processo é impedido, mesmo com as duas permissões, sem ler o prazo")]
    public async Task Consultar_Inscrito_Impedido()
    {
        CenarioDoPrazoDaManifestacao cenario = new();
        cenario.ComPrazo(1, -5, 5);
        cenario.Decidindo(new DecisoesDeAcessoDeTeste("betina.neves",
            PermissaoSelecao.ManifestacoesDeInteresseConsultar, PermissaoSelecao.ManifestacoesDeInteresseDefinirPrazo).InscritaNoProcesso());

        (await ConsultarAsync(cenario, 1)).Error!.Code.Should().Be(ProcessoSeletivoErrorCodes.ImpedidoPorInscricaoNoProcesso);

        await cenario.Verificador.ReceivedWithAnyArgs(1).AvaliarAsync(default!, default, default);
        await cenario.Prazos.DidNotReceiveWithAnyArgs().ObterVigenteAsync(default, default!, default);
    }

    private static Task<Result<PrazoDaManifestacaoDto>> ConsultarAsync(CenarioDoPrazoDaManifestacao cenario, int chamada, Guid? faseId = null) =>
        new ObterPrazoDaManifestacaoQueryHandler(new(cenario.Configuracoes, cenario.Verificador, cenario.Relogio), cenario.Prazos)
            .Handle(new(cenario.ProcessoId, faseId ?? cenario.FaseComChamadas.Id, chamada), CancellationToken.None);
}
