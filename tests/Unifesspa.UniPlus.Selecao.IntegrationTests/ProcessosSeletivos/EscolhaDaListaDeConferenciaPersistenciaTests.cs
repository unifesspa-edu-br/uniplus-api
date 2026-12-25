namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ApoioDoCadastroDasBancas;

/// <summary>A escolha da lista de conferência no banco: o que o repositório lê e o que o banco recusa.</summary>
public sealed class EscolhaDaListaDeConferenciaPersistenciaTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Fact(DisplayName = "A última escolha da análise é a de maior número, com os itens na ordem, e a anterior continua legível")]
    public async Task Obter_DepoisDaTroca_TrazAUltimaEAAnterior()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        EscolhaDaListaDeConferencia primeira = await EscolherAsync(processo, null, "Documentos", "Legível");
        EscolhaDaListaDeConferencia segunda = await EscolherAsync(processo, primeira, "Renda", "Comprovada", "Assinada");
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        EscolhaDaListaDeConferenciaRepository repositorio = new(contexto);

        EscolhaDaListaDeConferencia ultima = (await repositorio.ObterUltimaAsync(processo.Id, banca, default))!;
        IReadOnlyDictionary<Guid, EscolhaDaListaDeConferencia> porBanca = await repositorio.ObterUltimasAsync(processo.Id, [banca], default);
        EscolhaDaListaDeConferencia anterior = (await repositorio.ObterPorIdAsync(primeira.Id, default))!;

        (ultima.Id, ultima.Numero, porBanca[banca].Id, anterior.ListaNome).Should().Be((segunda.Id, 2, segunda.Id, "Documentos"));
        ultima.Itens.Select(static item => (item.Posicao, item.Chave.Valor, item.Texto))
            .Should().Equal((1, "item_1", "Comprovada"), (2, "item_2", "Assinada"));
    }

    [Fact(DisplayName = "A escolha e os itens copiados não mudam nem se apagam")]
    public async Task Registros_SomenteInclusao()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        await EscolherAsync(processo, null, "Documentos", "Legível");

        PostgresException[] recusas = [.. await RecusasDasEscolhasAsync(), .. await RecusasDosItensAsync()];

        recusas.Should().OnlyContain(static recusa => recusa.SqlState == PostgresErrorCodes.CheckViolation
            && recusa.MessageText.Contains("é protegida contra esta operação", StringComparison.Ordinal));
    }

    [Fact(DisplayName = "O banco recusa banca de outro processo e dois registros com o mesmo número na análise")]
    public async Task Restricoes_DaEscolha()
    {
        ProcessoSeletivo processo = await CenarioDeDesignacaoEmBanca.SemearAsync(fixture);
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        Guid deOutro = CenarioDeDesignacaoEmBanca.Banca(await CenarioDeDesignacaoEmBanca.SemearAsync(fixture));
        await EscolherAsync(processo, null, "Documentos", "Legível");

        (await InserirAsync(processo.Id, deOutro, 1)).ConstraintName.Should().Be("fk_escolhas_de_lista_conferencia_banca");
        (await InserirAsync(processo.Id, banca, 1)).ConstraintName.Should().Be("ux_escolhas_de_lista_conferencia_banca_numero");
    }

    private async Task<EscolhaDaListaDeConferencia> EscolherAsync(
        ProcessoSeletivo processo, EscolhaDaListaDeConferencia? anterior, string nome, params string[] textos)
    {
        ListaDeConferenciaCopiada lista = new(Guid.CreateVersion7(), nome.ToUpperInvariant(), nome,
            [.. textos.Select(static (texto, indice) => new ItemDaListaCopiado(ChaveLocal.Criar($"item_{indice + 1}").Value!, texto))]);
        EscolhaDaListaDeConferencia escolha = EscolhaDaListaDeConferencia.Registrar(
            processo.Id, CenarioDeDesignacaoEmBanca.Banca(processo), anterior, lista, Autora, Instante);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        new EscolhaDaListaDeConferenciaRepository(contexto).Adicionar(escolha);
        await contexto.SaveChangesAsync();
        return escolha;
    }

    private async Task<PostgresException[]> RecusasDasEscolhasAsync() =>
    [
        await RecusaAsync(fixture, $"UPDATE selecao.escolhas_de_lista_conferencia SET lista_nome = 'outra'"),
        await RecusaAsync(fixture, $"DELETE FROM selecao.escolhas_de_lista_conferencia"),
        await RecusaAsync(fixture, $"TRUNCATE selecao.escolhas_de_lista_conferencia CASCADE"),
    ];

    private async Task<PostgresException[]> RecusasDosItensAsync() =>
    [
        await RecusaAsync(fixture, $"UPDATE selecao.itens_da_escolha_de_lista SET texto = 'outro'"),
        await RecusaAsync(fixture, $"DELETE FROM selecao.itens_da_escolha_de_lista"),
        await RecusaAsync(fixture, $"TRUNCATE selecao.itens_da_escolha_de_lista"),
    ];

    private Task<PostgresException> InserirAsync(Guid processo, Guid banca, int numero) => RecusaAsync(fixture, $"""
        INSERT INTO selecao.escolhas_de_lista_conferencia (id, processo_seletivo_id, banca_id, numero, lista_id, lista_codigo, lista_nome,
            escolhida_por_emissor, escolhida_por_conta_id, escolhida_em)
        VALUES ({Guid.CreateVersion7()}, {processo}, {banca}, {numero}, {Guid.CreateVersion7()}, 'LISTA', 'Lista', 'emissor', 'conta', now())
        """);
}
