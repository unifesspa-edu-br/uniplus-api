namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.ManifestacoesDeInteresse;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Queries.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands.ManifestacoesDeInteresse;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.CadastroDeReserva;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Manifestacao;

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

    private static Task<Result<PrazoDaManifestacaoDto>> ConsultarAsync(CenarioDoPrazoDaManifestacao cenario, int chamada, Guid? faseId = null) =>
        new ObterPrazoDaManifestacaoQueryHandler(cenario.Configuracoes, cenario.Prazos, cenario.Relogio)
            .Handle(new(cenario.ProcessoId, faseId ?? cenario.FaseComChamadas.Id, chamada), CancellationToken.None);
}
