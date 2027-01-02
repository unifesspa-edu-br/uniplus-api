namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.AtribuicaoDosCadastros;

using AwesomeAssertions;

using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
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

    [Fact(DisplayName = "Lista juntas as pessoas em exercício de várias bancas, com as substituições de cada uma, e só das bancas pedidas")]
    public async Task ListarEmExercicio_VariasBancasComSubstituicao_NaoMisturaAsPessoas()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        await cenario.SubstituirAsync(Inicio);
        VinculosDaBanca daEtapa = await cenario.BancaDaEtapaAsync();
        DesignacaoNaBanca titular = await cenario.DesignarAsync(daEtapa, new("emissor", "titular"), FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(
            daEtapa, new("emissor", "suplente"), FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        cenario.Contexto.Add(SubstituicaoNaBanca.Criar(daEtapa.BancaId, titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(Inicio.AddDays(2), Inicio.AddDays(4)), Presidente, TextoSensivelCifrado.Reidratar([1, 2, 3]), Inicio));
        await cenario.Contexto.SaveChangesAsync();

        (await ListadasAsync(cenario, Inicio.AddDays(3), cenario.Banca.BancaId, daEtapa.BancaId))
            .Should().BeEquivalentTo([cenario.VicePresidencia.Id, suplente.Id]);
        (await ListadasAsync(cenario, Inicio.AddDays(3), daEtapa.BancaId)).Should().Equal(suplente.Id);
        (await ListadasAsync(cenario, Inicio.AddDays(4), daEtapa.BancaId)).Should().Equal(titular.Id);
    }

    [Fact(DisplayName = "Conduzem a presidência, o vice e quem substitui um deles; o substituído e o integrante, não")]
    public async Task ListarNaConducaoDoTrabalho_ComSubstituicao_DevolveSoQuemConduz()
    {
        await using CenarioDeDesignacaoParaAutorizacao cenario = await CriarAsync(fixture);
        VinculosDaBanca daEtapa = await cenario.BancaDaEtapaAsync();
        DesignacaoNaBanca titular = await cenario.DesignarAsync(daEtapa, new("emissor", "titular"), FuncaoNaBanca.Presidencia);
        DesignacaoNaBanca vice = await cenario.DesignarAsync(daEtapa, new("emissor", "vice-titular"), FuncaoNaBanca.VicePresidencia);
        await cenario.DesignarAsync(daEtapa, new("emissor", "integrante"), FuncaoNaBanca.Integrante);
        DesignacaoNaBanca suplente = await cenario.DesignarAsync(
            daEtapa, new("emissor", "suplente"), FuncaoNaBanca.Integrante, TitularidadeNaBanca.Suplente);
        cenario.Contexto.Add(SubstituicaoNaBanca.Criar(daEtapa.BancaId, titular.Id, suplente.Id,
            PeriodoDaSubstituicao.Criar(Inicio.AddDays(2), Inicio.AddDays(4)), Presidente, TextoSensivelCifrado.Reidratar([1, 2, 3]), Inicio));
        await cenario.Contexto.SaveChangesAsync();

        (await ConduzemAsync(cenario, daEtapa.BancaId, Inicio.AddDays(3))).Should().BeEquivalentTo([vice.Id, suplente.Id]);
        (await ConduzemAsync(cenario, daEtapa.BancaId, Inicio.AddDays(4))).Should().BeEquivalentTo([titular.Id, vice.Id]);
    }

    private static async Task<IEnumerable<Guid>> ConduzemAsync(CenarioDeDesignacaoParaAutorizacao cenario, Guid banca, DateTimeOffset instante) =>
        (await new DesignacoesDeQuemAvaliaRepository(cenario.Contexto, Options.Create(new TravaDoProcessoOptions()))
            .ListarNaConducaoDoTrabalhoAsync(banca, instante, CancellationToken.None)).Select(static designacao => designacao.Id);

    private static async Task<IEnumerable<Guid>> ListadasAsync(CenarioDeDesignacaoParaAutorizacao cenario, DateTimeOffset instante, params Guid[] bancas) =>
        (await new DesignacoesDeQuemAvaliaRepository(cenario.Contexto, Options.Create(new TravaDoProcessoOptions()))
            .ListarEmExercicioAsync(bancas, instante, CancellationToken.None)).Select(static designacao => designacao.Id);

    private static async Task<Guid?> EmExercicioAsync(CenarioDeDesignacaoParaAutorizacao cenario, PessoaDaBanca pessoa, DateTimeOffset instante) =>
        (await new DesignacoesDeQuemAvaliaRepository(cenario.Contexto, Options.Create(new TravaDoProcessoOptions()))
            .ObterEmExercicioAsync(cenario.Banca.BancaId, pessoa, instante, CancellationToken.None))?.Id;
}
