namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries.CadastrosDaBanca;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Domain.Entities;

public sealed class ListarDesignacoesEmExercicioQueryHandlerTests
{
    [Fact]
    public async Task Handle_PessoasEmExercicio_OrdenaPeloNomeEContaOsCadastrosEmAnalise()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesConduzir);
        DesignacaoNaBanca zelia = cenario.Designar(new("emissor-de-teste", "zelia", "Zélia de teste"));
        DesignacaoNaBanca angela = cenario.Designar(new("emissor-de-teste", "angela", "ângela de teste"));
        DesignacaoNaBanca bento = cenario.Designar(new("emissor-de-teste", "bento", "Bento de teste"));
        cenario.Designacoes.ListarEmExercicioAsync(
            Arg.Is<IReadOnlyCollection<Guid>>(bancas => bancas.Single() == cenario.Banca.Id), Arg.Any<DateTimeOffset>(), Arg.Any<CancellationToken>())
            .Returns([zelia, angela, bento]);
        cenario.Reader.ContarEmAnaliseAsync(default!, default).ReturnsForAnyArgs(new Dictionary<Guid, int> { [bento.Id] = 2 });

        IReadOnlyList<DesignacaoEmExercicioDto> designacoes = await cenario.ListarDesignacoesAsync();

        designacoes.Should().Equal(new DesignacaoEmExercicioDto(angela.Id, "ângela de teste", 0),
            new DesignacaoEmExercicioDto(bento.Id, "Bento de teste", 2), new DesignacaoEmExercicioDto(zelia.Id, "Zélia de teste", 0));
    }

    [Fact]
    public async Task Handle_NomeNaoInformado_ApareceNulo()
    {
        CenarioDaConsultaDosCadastros cenario = new(PermissaoSelecao.AvaliacoesConduzir);
        DesignacaoNaBanca semNome = cenario.Designar(new("emissor-de-teste", "sem-nome"));
        cenario.Designacoes.ListarEmExercicioAsync(default!, default, default).ReturnsForAnyArgs([semNome]);

        (await cenario.ListarDesignacoesAsync()).Should().Equal(new DesignacaoEmExercicioDto(semNome.Id, null, 0));
    }
}
