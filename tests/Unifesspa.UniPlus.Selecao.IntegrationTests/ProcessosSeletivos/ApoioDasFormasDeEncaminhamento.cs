namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;

/// <summary>Grava e lê, em cada teste, as formas de encaminhamento de uma banca de um processo já semeado.</summary>
internal static class ApoioDasFormasDeEncaminhamento
{
    internal static readonly DateTimeOffset Instante = new(2027, 1, 20, 12, 30, 0, TimeSpan.Zero);

    internal static readonly PessoaDaBanca Autora = new("emissor", "conta-da-unidade", "Fernanda Drumond");

    internal static FormaDeEncaminhamentoRepository Repositorio(UniPlusDbContext contexto, TimeSpan espera) =>
        new(contexto, Options.Create(new TravaDoProcessoOptions { EsperaMaxima = espera }));

    /// <summary>Lê a forma em vigor e inclui a definição seguinte, na transação do contexto.</summary>
    internal static async Task DefinirAsync(UniPlusDbContext contexto, ProcessoSeletivo processo, FormaDeEncaminhamento forma)
    {
        Guid banca = CenarioDeDesignacaoEmBanca.Banca(processo);
        FormaDeEncaminhamentoRepository repositorio = Repositorio(contexto, ApoioDoBloqueioDaBanca.EsperaMaxima);
        FormaEmVigor emVigor = (await repositorio.ObterEmVigorAsync(processo.Id, [banca], default))[banca];
        repositorio.Adicionar(DefinicaoDaFormaDeEncaminhamento.Registrar(processo.Id, banca, emVigor, forma, Autora, Instante));
        await contexto.SaveChangesAsync();
    }

    internal static async Task DefinirAsync(ProcessoSeletivoDbFixture fixture, ProcessoSeletivo processo, params FormaDeEncaminhamento[] formas)
    {
        foreach (FormaDeEncaminhamento forma in formas)
        {
            await using UniPlusDbContext contexto = fixture.CreateDbContext();
            await DefinirAsync(contexto, processo, forma);
        }
    }

    /// <summary>Inclui a linha sem passar pelo domínio, para provar o que o banco recusa.</summary>
    internal static async Task InserirAsync(ProcessoSeletivoDbFixture fixture, Guid processo, Guid banca, int numero, string? anterior, string forma)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        await contexto.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO selecao.formas_de_encaminhamento
                (id, processo_seletivo_id, banca_id, numero, forma_anterior, forma, definida_por_emissor, definida_por_conta_id, definida_em)
            VALUES ({Guid.CreateVersion7()}, {processo}, {banca}, {numero}, {anterior}, {forma}, 'emissor', 'conta', now())
            """);
    }
}
