namespace Unifesspa.UniPlus.Selecao.IntegrationTests.Recursos;

using Npgsql;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Inscricoes;

/// <summary>
/// O julgamento decidido e o seguinte de uma inscrição, gravados por SQL, e um julgamento de uma inscrição de outro processo.
/// </summary>
internal sealed class CenarioDoJulgamentoGravado
{
    private static readonly string[] CriadosNoCenario =
    [
        "banca", "designacao", "julgamento", "encaminhamento", "propostaDevolvida", "proposta", "votacao",
        "seguinte", "encaminhamentoDoSeguinte", "propostaDoSeguinte",
    ];

    private readonly CenarioDoRecursoGravado _recurso;

    private CenarioDoJulgamentoGravado(CenarioDoRecursoGravado recurso, IReadOnlyDictionary<string, Guid> identificadores)
    {
        _recurso = recurso;
        Identificadores = identificadores;
    }

    internal IReadOnlyDictionary<string, Guid> Identificadores { get; }

    internal static async Task<CenarioDoJulgamentoGravado> CriarAsync(InscricaoDbFixture fixture)
    {
        CenarioDoRecursoGravado recurso = await CenarioDoRecursoGravado.CriarAsync(fixture);
        Guid motivo = await GravarMotivoAsync(recurso);
        Dictionary<string, Guid> identificadores = await GravarJulgamentosAsync(recurso, motivo);
        Dictionary<string, Guid> deOutroProcesso = await GravarJulgamentosAsync(await CenarioDoRecursoGravado.CriarAsync(fixture), motivo);
        foreach ((string nome, Guid valor) in deOutroProcesso) { identificadores.Add($"{nome}DeOutroProcesso", valor); }

        return new(recurso, identificadores);
    }

    internal UniPlusDbContext CriarContexto() => _recurso.CriarContexto();

    internal Task IncluirAsync(string tabela, string alteracoes = "") =>
        _recurso.ExecutarAsync(LinhasDoJulgamento.Inserir(tabela, Identificadores, alteracoes));

    internal Task<PostgresException> RecusaDaInclusaoAsync(string tabela, string alteracoes) =>
        RecusaAsync(LinhasDoJulgamento.Inserir(tabela, Identificadores, alteracoes));

    internal Task<PostgresException> RecusaAsync(string sql) => _recurso.RecusaAsync(sql);

    private static async Task<Dictionary<string, Guid>> GravarJulgamentosAsync(CenarioDoRecursoGravado cenario, Guid motivo)
    {
        RecursoApresentado recurso = await cenario.GravarAsync(CenarioDoRecursoGravado.Envio(
            CenarioDoRecursoGravado.Texto, CenarioDoRecursoGravado.Classificacao, CenarioDoRecursoGravado.Homologacao));
        Dictionary<string, Guid> identificadores = CriadosNoCenario.ToDictionary(static nome => nome, static _ => Guid.CreateVersion7(), StringComparer.Ordinal);
        identificadores["motivo"] = motivo;
        identificadores["processo"] = recurso.ProcessoSeletivoId;
        identificadores["inscricao"] = recurso.InscricaoId;
        identificadores["versao"] = cenario.Prazo.VersaoConfiguracaoId;
        identificadores["fase"] = CenarioDoRecursoGravado.Classificacao.Lugar.TipoFaseOrigemId!.Value;
        identificadores["decisaoRecorrida"] = DecisaoRecorrida(recurso, TipoMotivoDeDecisao.Classificacao);
        identificadores["outraDecisaoRecorrida"] = DecisaoRecorrida(recurso, TipoMotivoDeDecisao.HomologacaoDasInscricoes);
        await cenario.ExecutarAsync(InserirBancaComDesignacao(identificadores));
        await cenario.ExecutarAsync(JulgamentosComANotaCorrigida(identificadores));

        return identificadores;
    }

    // A nota fica fora das linhas do julgamento, que também se incluem em um banco ainda sem a tabela dela.
    private static string JulgamentosComANotaCorrigida(Dictionary<string, Guid> identificadores) =>
        LinhasDoJulgamento.JulgamentoDecididoESeguinte(identificadores)
        + LinhasDoJulgamento.Inserir("notas_da_proposta", identificadores, "area_codigo='MATEMATICA'");

    private static Guid DecisaoRecorrida(RecursoApresentado recurso, TipoMotivoDeDecisao tipo) =>
        recurso.Decisoes.Single(decisao => decisao.TipoDeDecisao == tipo).Id;

    private static async Task<Guid> GravarMotivoAsync(CenarioDoRecursoGravado cenario)
    {
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.Classificacao.Codigo(),
            $"TESTE_{Guid.NewGuid():N}".ToUpperInvariant(), "Motivo fictício", null, SentidoDoMotivo.Favoravel)).Value!;
        await using UniPlusDbContext contexto = cenario.CriarContexto();
        contexto.Add(motivo);
        await contexto.SaveChangesAsync();
        return motivo.Id;
    }

    // O banco só aceita, sem a declaração dela na fase ou na etapa, a banca já retirada; e só aceita designação antes da retirada.
    private static string InserirBancaComDesignacao(Dictionary<string, Guid> identificadores) => $"""
        INSERT INTO selecao.bancas (id, processo_seletivo_id, chave_local, lugar, filtro_de_modalidades_declarado)
        VALUES ('{identificadores["banca"]}', '{identificadores["processo"]}', 'banca_de_recurso', 'FASE', false);
        INSERT INTO selecao.designacoes_na_banca
            (id, banca_id, pessoa_emissor, pessoa_conta_id, titularidade, funcao_na_banca, vigente_de, created_at)
        VALUES ('{identificadores["designacao"]}', '{identificadores["banca"]}', 'emissor', 'conta', 'TITULAR', 'PRESIDENCIA', now(), now());
        UPDATE selecao.bancas SET retirada_na_versao = 1 WHERE id = '{identificadores["banca"]}';
        """;
}
