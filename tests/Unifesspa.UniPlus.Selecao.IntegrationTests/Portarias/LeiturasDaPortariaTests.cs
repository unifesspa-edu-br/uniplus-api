namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Portarias;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Monolito.Persistencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;

/// <summary>Com mais de uma portaria no processo, cada leitura traz só o que pede.</summary>
public sealed class LeiturasDaPortariaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A leitura da composição traz o número e só o identificador da conta citada, na portaria de duas análises")]
    public async Task ListarCitadas_PortariaDeDuasAnalises_SoAContaCitada()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao portaria, PessoaDaPortaria citada, _) = await DeDuasAnalisesAsync(c);
        await PortariaComPessoaAsync(c, "PORTARIA 5/2025", "conta-a");

        IReadOnlyList<PortariaCitada> lidas = await Repositorio(c)
            .ListarCitadasAsync(c.ProcessoId, [(portaria.Id, new("emissor", "conta-a"))], default);

        PortariaCitada lida = lidas.Should().ContainSingle().Subject;
        (lida.PortariaId, lida.Numero).Should().Be((portaria.Id, portaria.Numero));
        lida.Pessoas.Should().Equal(new PessoaCitada(citada.Id, new("emissor", "conta-a")));
    }

    [Fact(DisplayName = "A leitura da composição pede ao banco só as contas citadas, sem o nome nem o termo das pessoas")]
    public async Task ListarCitadas_ComandosEnviados_FiltramPelaContaSemNomeNemTermo()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao portaria, _, _) = await DeDuasAnalisesAsync(c);
        ApoioDaPersistenciaDoProcessoSeletivo.CapturadorDeSql capturador = new();
        await using MonolitoDbContext leitura = new(new DbContextOptionsBuilder<MonolitoDbContext>()
            .UseNpgsql(fixture.ConnectionString).UseSnakeCaseNamingConvention().AddInterceptors(capturador).Options);

        await ApoioDaPortariaConcorrente.Portarias(leitura)
            .ListarCitadasAsync(c.ProcessoId, [(portaria.Id, new("emissor", "conta-a"))], default);

        string dasPessoas = capturador.Comandos.Should()
            .ContainSingle(sql => sql.Contains("pessoas_da_portaria", StringComparison.Ordinal)).Subject;
        dasPessoas[dasPessoas.IndexOf("WHERE", StringComparison.Ordinal)..].Should().Contain("pessoa_emissor").And.Contain("pessoa_conta_id");
        capturador.Comandos.Should().NotContain(sql => sql.Contains("pessoa_nome", StringComparison.Ordinal)
            || sql.Contains("termo_id", StringComparison.Ordinal));
    }

    private static async Task<(PortariaDeDesignacao Portaria, PessoaDaPortaria DaEtapa, Guid AnaliseDaEtapa)> DeDuasAnalisesAsync(
        CenarioDeDesignacaoParaAutorizacao c)
    {
        Guid daEtapa = (await c.BancaDaEtapaAsync()).BancaId;
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, "PORTARIA 4/2025", daEtapa, c.Banca.BancaId);
        PessoaDaPortaria pessoa = await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(
            c.Contexto, portaria.Id, new("emissor", "conta-a"), daEtapa);
        await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(c.Contexto, portaria.Id, new("emissor", "conta-b"), c.Banca.BancaId);
        c.Contexto.ChangeTracker.Clear();
        return (portaria, pessoa, daEtapa);
    }

    [Fact(DisplayName = "A leitura por análises traz só as pessoas das análises pedidas")]
    public async Task ObterComPessoasDasAnalises_PortariaDeDuasAnalises_SoAsPedidas()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao portaria, PessoaDaPortaria daEtapa, Guid analise) = await DeDuasAnalisesAsync(c);

        PortariaDeDesignacao? lida = await Repositorio(c).ObterComPessoasDasAnalisesAsync(c.ProcessoId, portaria.Id, [analise], default);

        lida!.Analises.Should().HaveCount(2);
        lida.Pessoas.Should().ContainSingle().Which.Id.Should().Be(daEtapa.Id);
    }

    [Fact(DisplayName = "A leitura por conta traz só os registros dela, inclusive o retirado")]
    public async Task ListarDaPessoa_ComOutraContaNaPortaria_SoOsRegistrosDaConta()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao uma, PessoaDaPortaria naUma) = await PortariaComPessoaAsync(c, "PORTARIA 2/2025", "conta-a");
        (PortariaDeDesignacao outra, PessoaDaPortaria naOutra) = await PortariaComPessoaAsync(c, "PORTARIA 3/2025", "conta-a");
        await PortariasNoBancoDeTeste.IncluirNaAnaliseAsync(
            c.Contexto, uma.Id, new("emissor", "conta-b"), naUma.AnaliseId);
        await RetirarAsync(c, outra.Id, naOutra.Id);

        IReadOnlyList<PortariaDeDesignacao> lidas = await Repositorio(c)
            .ListarDaPessoaAsync(c.ProcessoId, new("emissor", "conta-a"), default);

        lidas.SelectMany(p => p.Pessoas).Select(p => p.Id).Should().BeEquivalentTo([naUma.Id, naOutra.Id]);
        lidas.SelectMany(p => p.Pessoas).Should().ContainSingle(p => p.Retirada);
    }

    private static async Task RetirarAsync(CenarioDeDesignacaoParaAutorizacao c, Guid portariaId, Guid pessoaId)
    {
        c.Contexto.ChangeTracker.Clear();
        PortariaDeDesignacao portaria = await c.Contexto.Set<PortariaDeDesignacao>().Include(p => p.Pessoas)
            .SingleAsync(p => p.Id == portariaId);
        portaria.Retirar(pessoaId, new("emissor", "autora-da-portaria"), DateTimeOffset.UtcNow);
        await c.Contexto.SaveChangesAsync();
        c.Contexto.ChangeTracker.Clear();
    }

    [Fact(DisplayName = "A lista lê as portarias sem as pessoas e conta só as das análises pedidas")]
    public async Task ContarPessoas_ComDuasPortarias_ContaSemLerAsPessoas()
    {
        await using CenarioDeDesignacaoParaAutorizacao c = await CenarioDeDesignacaoParaAutorizacao.CriarAsync(fixture);
        (PortariaDeDesignacao uma, PessoaDaPortaria pessoa) = await PortariaComPessoaAsync(c, "PORTARIA 2/2025", "conta-a");
        (PortariaDeDesignacao outra, _) = await PortariaComPessoaAsync(c, "PORTARIA 3/2025", "conta-b");
        c.Contexto.ChangeTracker.Clear();

        IReadOnlyList<PortariaDeDesignacao> lidas = await Repositorio(c).ListarSemPessoasAsync(c.ProcessoId, default);
        IReadOnlyDictionary<Guid, int> contadas = await Repositorio(c).ContarPessoasAsync(c.ProcessoId, [pessoa.AnaliseId], default);

        // O processo do cenário já tem a portaria dele, com o presidente e o vice.
        lidas.Select(p => p.Id).Should().Contain([uma.Id, outra.Id]);
        lidas.Should().OnlyContain(p => p.Pessoas.Count == 0);
        (contadas[uma.Id], contadas[outra.Id]).Should().Be((1, 1));
        (await Repositorio(c).ContarPessoasAsync(c.ProcessoId, [Guid.NewGuid()], default)).Should().BeEmpty();
    }

    private static PortariaDeDesignacaoRepository Repositorio(CenarioDeDesignacaoParaAutorizacao c) =>
        ApoioDaPortariaConcorrente.Portarias(c.Contexto);

    private static async Task<(PortariaDeDesignacao Portaria, PessoaDaPortaria Pessoa)> PortariaComPessoaAsync(
        CenarioDeDesignacaoParaAutorizacao c, string numero, string conta)
    {
        PortariaDeDesignacao portaria = await PortariasNoBancoDeTeste.CadastrarAsync(
            c.Contexto, c.ProcessoId, numero, (await c.BancaDaEtapaAsync()).BancaId);
        return (portaria, await PortariasNoBancoDeTeste.IncluirAsync(c.Contexto, portaria.Id, new("emissor", conta)));
    }
}
