namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

public sealed class CitacoesEmMultiplasPortariasTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact]
    public async Task ListarCitadas_MultiplasPortariasEEmissores_RetornaSomenteIdentidadesCitadasEmCadaPortaria()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        Guid analise = (await c.BancaDaEtapaAsync()).BancaId;
        PortariaDeDesignacao primeira = await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, "PORTARIA 41/2025", analise);
        PortariaDeDesignacao segunda = await PortariasNoBancoDeTeste.CadastrarAsync(c.Contexto, c.ProcessoId, "PORTARIA 42/2025", analise);
        PessoaDaPortaria[] pessoasPrimeira = await IncluirCombinacoesAsync(c, primeira.Id);
        PessoaDaPortaria[] pessoasSegunda = await IncluirCombinacoesAsync(c, segunda.Id);
        c.Contexto.ChangeTracker.Clear();

        IReadOnlyList<PortariaCitada> lidas = await ApoioDaPortariaConcorrente.Portarias(c.Contexto).ListarCitadasAsync(
            c.ProcessoId, [(primeira.Id, new("emissor-a", "conta-a")), (primeira.Id, new("emissor-b", "conta-b")),
                (segunda.Id, new("emissor-a", "conta-b")), (segunda.Id, new("emissor-b", "conta-a"))], default);

        ConferirCitacoes(lidas, primeira.Id, segunda.Id, pessoasPrimeira, pessoasSegunda);
    }

    private static void ConferirCitacoes(
        IReadOnlyList<PortariaCitada> lidas, Guid primeira, Guid segunda,
        PessoaDaPortaria[] pessoasPrimeira, PessoaDaPortaria[] pessoasSegunda)
    {
        lidas.Select(p => p.PortariaId).Should().BeEquivalentTo([primeira, segunda]);
        lidas.Single(p => p.PortariaId == primeira).Pessoas.Should().BeEquivalentTo(new[]
        {
            new PessoaCitada(pessoasPrimeira[0].Id, new("emissor-a", "conta-a")),
            new PessoaCitada(pessoasPrimeira[3].Id, new("emissor-b", "conta-b")),
        });
        lidas.Single(p => p.PortariaId == segunda).Pessoas.Should().BeEquivalentTo(new[]
        {
            new PessoaCitada(pessoasSegunda[1].Id, new("emissor-a", "conta-b")),
            new PessoaCitada(pessoasSegunda[2].Id, new("emissor-b", "conta-a")),
        });
    }

    private static async Task<PessoaDaPortaria[]> IncluirCombinacoesAsync(CenarioDeDesignacaoParaAutorizacao c, Guid portariaId)
    {
        PessoaDaBanca[] pessoas = [new("emissor-a", "conta-a"), new("emissor-a", "conta-b"),
            new("emissor-b", "conta-a"), new("emissor-b", "conta-b")];
        List<PessoaDaPortaria> incluidas = [];
        foreach (PessoaDaBanca pessoa in pessoas)
        {
            incluidas.Add(await PortariasNoBancoDeTeste.IncluirAsync(c.Contexto, portariaId, pessoa));
        }

        return [.. incluidas];
    }
}
