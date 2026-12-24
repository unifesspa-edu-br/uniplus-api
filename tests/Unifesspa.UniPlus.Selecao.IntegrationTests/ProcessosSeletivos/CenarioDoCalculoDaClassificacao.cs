namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using Microsoft.EntityFrameworkCore;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;

/// <summary>Um processo publicado, com inscrições enviadas, em que os testes registram cálculos da classificação.</summary>
internal sealed record CenarioDoCalculoDaClassificacao(Guid ProcessoId, Guid VersaoId)
{
    internal static readonly string[] Tabelas =
    [
        "calculos_da_classificacao", "ofertas_do_calculo", "vagas_da_oferta_no_calculo", "participacoes_na_classificacao",
        "edicoes_comparadas_na_nota", "eliminacoes_da_classificacao", "classificados_nas_vagas", "colocacoes_na_lista_de_espera",
        "inscricoes_no_calculo",
    ];

    internal static async Task<CenarioDoCalculoDaClassificacao> CriarAsync(ProcessoSeletivoDbFixture fixture)
    {
        ProcessoSeletivoPublicacaoSeeder.Resultado publicado = await ProcessoSeletivoPublicacaoSeeder.PublicarAsync(
            fixture.CreateDbContext, ProcessoSeletivoPublicacaoSeeder.NovoProcessoConforme("Registro do cálculo"));
        return new(publicado.ProcessoId, publicado.VersaoId);
    }

    internal async Task<Guid[]> InscreverAsync(UniPlusDbContext contexto, int quantidade)
    {
        InscricaoRecord[] inscricoes = [.. Enumerable.Range(0, quantidade)
            .Select(_ => ApoioDaUnidadeDaFaseNaVersaoVigente.InscricaoSubmetida(ProcessoId, CenarioDeDesignacaoParaAutorizacao.Inicio))];
        contexto.Inscricoes.AddRange(inscricoes);
        await contexto.SaveChangesAsync();
        return [.. inscricoes.Select(static inscricao => inscricao.Id)];
    }

    /// <summary>Grava uma inscrição e a copia dentro do banco: passar milhares delas pelo contexto custaria mais do que o que se mede.</summary>
    internal async Task<Guid[]> InscreverEmMassaAsync(UniPlusDbContext contexto, int quantidade)
    {
        Guid modelo = (await InscreverAsync(contexto, 1)).Single();
        await contexto.Database.ExecuteSqlAsync($"""
            INSERT INTO selecao.inscricoes
            SELECT copia.* FROM selecao.inscricoes AS modelo
            CROSS JOIN generate_series(2, {quantidade}) AS n
            CROSS JOIN LATERAL jsonb_populate_record(modelo, jsonb_build_object(
                'id', uuidv7(), 'conta_id', 'conta-' || n, 'cpf_indice', '\x' || md5(n::text), 'numero_inscricao', 'UNI-' || lpad(n::text, 8, '0'))) AS copia
            WHERE modelo.id = {modelo}
            """);
        contexto.ChangeTracker.Clear();
        return await contexto.Inscricoes.Where(inscricao => inscricao.ProcessoSeletivoId == ProcessoId)
            .OrderBy(static inscricao => inscricao.Id).Select(static inscricao => inscricao.Id).ToArrayAsync();
    }

    internal CalculoDaClassificacao Registrar(ClassificacaoCalculada resultado, int numero = 1) => CalculoDaClassificacao.Registrar(
        OcorrenciaDoItemDoEdital.Criar(ProcessoId, "resultado-preliminar", 1), numero, new(VersaoId, Guid.CreateVersion7(), new string('b', 64)),
        resultado, new("conta-ficticia", "Servidora de Teste", CenarioDeDesignacaoParaAutorizacao.Inicio));

    /// <summary>Grava, pelo repositório, um cálculo concluído que tem linhas nas nove tabelas.</summary>
    internal async Task<CalculoDaClassificacao> GravarConcluidoAsync(UniPlusDbContext contexto)
    {
        Guid[] inscricoes = await InscreverAsync(contexto, ResultadosDaClassificacaoDeTeste.InscricoesDaConcluida);
        return await GravarAsync(contexto, ResultadosDaClassificacaoDeTeste.Concluida(inscricoes));
    }

    internal async Task<CalculoDaClassificacao> GravarAsync(UniPlusDbContext contexto, ClassificacaoCalculada resultado)
    {
        CalculoDaClassificacao calculo = Registrar(resultado);
        new CalculosDaClassificacaoRepository(contexto).Adicionar(calculo);
        await contexto.SaveChangesAsync();
        return calculo;
    }

    /// <summary>Lê o cálculo com todas as partes dele, sem o que o contexto já tenha em memória.</summary>
    internal static Task<CalculoDaClassificacao> LerAsync(UniPlusDbContext contexto, Guid id) =>
        contexto.CalculosDaClassificacao.AsNoTracking().AsSplitQuery()
            .Include(static c => c.Inscricoes)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Vagas)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Edicoes).ThenInclude(static e => e.Eliminacoes)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Vaga)
            .Include(static c => c.Ofertas).ThenInclude(static o => o.Participacoes).ThenInclude(static p => p.Colocacoes)
            .SingleAsync(c => c.Id == id);
}
