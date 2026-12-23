namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.CenarioDeDesignacaoParaAutorizacao;

public sealed class DesignacoesDeQuemAvaliaRepositoryTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ObterEmExercicio_TitularQueTambemSubstituiOutro_DevolveADesignacaoUmaVez()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);

        (await EmExercicioAsync(cenario, Vice, Inicio.AddDays(3))).Should().Be(cenario.VicePresidencia.Id);
        (await EmExercicioAsync(cenario, Presidente, Inicio.AddDays(3))).Should().BeNull();
    }

    [Fact]
    public async Task ObterEmExercicio_ForaDaVigenciaOuDeOutroEmissor_NaoEncontra()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);

        (await EmExercicioAsync(cenario, Presidente, Inicio.AddDays(1))).Should().Be(cenario.Presidencia.Id);
        (await EmExercicioAsync(cenario, Presidente, Inicio.AddDays(-1))).Should().BeNull();
        (await EmExercicioAsync(cenario, new PessoaDaBanca("outro-emissor", Presidente.ContaId), Inicio.AddDays(1))).Should().BeNull();
    }

    private static async Task<Guid?> EmExercicioAsync(CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, DateTimeOffset instante) =>
        (await new DesignacoesDeQuemAvaliaRepository(cenario.Contexto, Options.Create(new TravaDoProcessoOptions()))
            .ObterEmExercicioAsync(cenario.Banca.BancaId, pessoa, instante, CancellationToken.None))?.Id;
}
