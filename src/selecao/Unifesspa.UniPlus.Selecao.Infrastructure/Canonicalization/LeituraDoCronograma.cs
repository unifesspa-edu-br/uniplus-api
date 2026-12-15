namespace Unifesspa.UniPlus.Selecao.Infrastructure.Canonicalization;

using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

using Unifesspa.UniPlus.Kernel.Domain.Cidades;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.HomologacaoDasInscricoes;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Leitura das fases do cronograma.
/// </summary>
internal static class LeituraDoCronograma
{
    private static readonly string[] ChavesDaFase =
    [
        "id", "chave", "ordem", "noMesmoMomentoDaAnterior", "tipoFaseOrigemId", "codigo", "tipoFaseNome", "origemData", "agrupaEtapas", "permitePedidoDeReenvio",
        "coletaInscricao", "coletaSolicitacaoIsencao", "organizadaEmChamadas", "inicio", "fim", "publicacoesPrevistas",
        "bancasRequeridas", "regraRecurso", "unidadeResponsavel", "tiposDeDecisao", "regraDeHomologacao", "referenciaTemporalDosDados",
    ];

    /// <summary>
    /// O cronograma de fases: <c>origemCandidatos</c> é lido e validado para
    /// fechar a gramática, mas <b>não é propagado</b> — é atributo de raiz do agregado
    /// (<c>ProcessoSeletivo.Identidade.OrigemCandidatos</c>), imutável após a criação (nenhum
    /// <c>Definir*</c> o altera), e por isso nada aqui precisa repô-lo.
    /// </summary>
    internal static IReadOnlyList<FaseCronograma> LerCronogramaFases(LeitorEnvelope leitor, JsonObject payload, List<ConferenciaDaBancaDeclarada>? conferencias = null)
    {
        JsonObject bloco = leitor.Objeto(payload, "cronogramaFases", "$");
        leitor.ExigirChaves(bloco, "cronogramaFases", "origemCandidatos", "fases");

        leitor.CodigoDeContrato<OrigemCandidatos>(bloco, "origemCandidatos", "cronogramaFases");

        JsonArray array = leitor.Array(bloco, "fases", "cronogramaFases");
        return leitor.Falhou ? [] : LerFases(leitor, array, conferencias ?? []);
    }

    private static List<FaseCronograma> LerFases(LeitorEnvelope leitor, JsonArray array, List<ConferenciaDaBancaDeclarada> conferencias)
    {
        List<FaseCronograma> fases = [];
        for (int i = 0; i < array.Count; i++)
        {
            FaseCronograma? fase = LerFase(leitor, leitor.ItemObjeto(array, i, "cronogramaFases.fases"), $"cronogramaFases.fases[{i}]", conferencias);
            if (fase is null)
            {
                return [];
            }

            fases.Add(fase);
        }

        ChavesNoEnvelope.ExigirUnicas(leitor, fases.Select(static fase => fase.Chave), "cronogramaFases.fases");
        return leitor.Falhou ? [] : fases;
    }

    private static FaseCronograma? LerFase(LeitorEnvelope leitor, JsonObject item, string path, List<ConferenciaDaBancaDeclarada> conferencias)
    {
        leitor.ExigirChaves(item, path, [.. ChavesDaFase, .. VinculosDaPreAnaliseNoEnvelope.DaFase(leitor.SchemaVersion)]);

        Guid id = leitor.Identificador(item, "id", path);
        ChaveLocal chave = ChavesNoEnvelope.Ler(leitor, item, path);
        int ordem = leitor.Inteiro(item, "ordem", path);
        OrigemDoTipoDeFase? origem = LerOrigemDoTipoDeFase(leitor, item, path);
        DecisoesDeCronogramaDaFase decisoes = LerDecisoesSemUnidade(leitor, item, path, ordem);

        return leitor.Falhou || origem is null
            ? null
            : LerFilhasEMontar(leitor, item, path, (id, chave), origem, decisoes, conferencias);
    }

    // O nome ausente já falhou a leitura; sem ele a origem não existe, e quem chamou não monta a fase.
    private static OrigemDoTipoDeFase? LerOrigemDoTipoDeFase(LeitorEnvelope leitor, JsonObject item, string path)
    {
        Guid origemId = leitor.Identificador(item, "tipoFaseOrigemId", path);
        string codigo = leitor.TextoNaoVazio(item, "codigo", path, LimitesDoEnvelope.FaseCodigo);
        OrigemDataFase origemData = leitor.CodigoDeContrato<OrigemDataFase>(item, "origemData", path);
        bool agrupaEtapas = leitor.Booleano(item, "agrupaEtapas", path);
        bool permitePedidoDeReenvio = leitor.Booleano(item, "permitePedidoDeReenvio", path);
        bool coletaInscricao = leitor.Booleano(item, "coletaInscricao", path);
        bool coletaSolicitacaoIsencao = leitor.Booleano(item, "coletaSolicitacaoIsencao", path);
        bool organizadaEmChamadas = leitor.Booleano(item, "organizadaEmChamadas", path);
        string? nome = leitor.TextoNaoVazio(item, "tipoFaseNome", path, LimitesDoEnvelope.TipoFaseNome);

        return string.IsNullOrWhiteSpace(nome)
            ? null
            : new(origemId, codigo, origemData, agrupaEtapas, permitePedidoDeReenvio, coletaInscricao, coletaSolicitacaoIsencao, organizadaEmChamadas) { Nome = nome };
    }

    // A unidade responsável vem depois das filhas na ordem da gramática, e completa estas decisões.
    private static DecisoesDeCronogramaDaFase LerDecisoesSemUnidade(
        LeitorEnvelope leitor, JsonObject item, string path, int ordem) =>
        new(ordem, leitor.InstanteOpcional(item, "inicio", path), leitor.InstanteOpcional(item, "fim", path), null)
        {
            NoMesmoMomentoDaAnterior = leitor.Booleano(item, "noMesmoMomentoDaAnterior", path),
            EtapaDePreAnaliseChave = VinculosDaPreAnaliseNoEnvelope.LerDaFase(leitor, item, path),
            ReferenciaTemporalDosDados = LeituraDosDados.LerReferenciaTemporalDadosPolitica(leitor, item, path),
        };

    private static FaseCronograma? LerFilhasEMontar(
        LeitorEnvelope leitor,
        JsonObject item,
        string path,
        (Guid Id, ChaveLocal Chave) identidade,
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase decisoes,
        List<ConferenciaDaBancaDeclarada> conferencias)
    {
        IReadOnlyList<ProdutoDaFase> produtos = LerProdutosDaFase(leitor, item, path);
        BancasLidas<BancaRequerida> bancas = leitor.Falhou ? new(path) : LerBancasRequeridas(leitor, item, path);
        conferencias.AddRange(bancas.Conferencias);
        RegraRecursoFase? regraRecurso = leitor.Falhou ? null : LeituraDosPrazosDeRecurso.LerRegraRecursoFase(leitor, item, path);
        UnidadeResponsavelSnapshot? unidade = leitor.Falhou ? null : LerUnidadeResponsavel(leitor, item, path);
        IReadOnlyList<string> tipos = leitor.Falhou ? [] : TiposDeDecisaoNoEnvelope.Ler(leitor, item, path);
        RegraDeHomologacaoDasInscricoes? regraDeHomologacao = leitor.Falhou ? null : RegraDeHomologacaoNoEnvelope.Ler(leitor, item, path);

        return leitor.Falhou
            ? null
            : Montar(
                leitor, identidade, origem, decisoes with { UnidadeResponsavel = unidade },
                new(produtos, regraRecurso, tipos, regraDeHomologacao), bancas, path);
    }

    private static FaseCronograma? Montar(
        LeitorEnvelope leitor,
        (Guid Id, ChaveLocal Chave) identidade,
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase decisoes,
        PublicacoesDaFase publicacoes,
        BancasLidas<BancaRequerida> bancas,
        string caminho)
    {
        Result<FaseCronograma> fase = ConferirEReidratar(identidade, origem, decisoes, publicacoes, bancas.Bancas);
        if (fase.IsFailure)
        {
            return leitor.Propagar<FaseCronograma?>(LeitorEnvelope.NoProprioItem(fase.Errors), caminho);
        }

        bancas.ExigirQueSeguemARaiz(leitor, fase.Value!.BancasRequeridas.ToDictionary(static banca => banca.Id, static banca => banca.PosicaoNoTipo));

        return leitor.Falhou ? null : fase.Value;
    }

    // A âncora do recurso e os candidatos atendidos são conferidos pelo mesmo predicado do agregado:
    // a fábrica só tem throw para esses estados, porque nenhum caminho de escrita os produz, e um
    // envelope incoerente tem de virar recusa nomeada.
    private static Result<FaseCronograma> ConferirEReidratar(
        (Guid Id, ChaveLocal Chave) identidade,
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase decisoes,
        PublicacoesDaFase publicacoes,
        IReadOnlyList<BancaRequerida> bancas)
    {
        if (AncoraDoRecursoDaFase.Violacao(publicacoes.Produtos, publicacoes.RegraRecurso?.ProdutoAncoraId) is { } violacaoDaAncora)
        {
            return Result<FaseCronograma>.Failure(violacaoDaAncora.Error);
        }

        IReadOnlyList<FieldError> violacoes = CandidatosAtendidosPelasBancas.Violacoes(bancas);
        return violacoes.Count > 0
            ? Result<FaseCronograma>.ValidationFailure(violacoes)
            : Reidratar(identidade, origem, decisoes, publicacoes, bancas);
    }

    private static Result<FaseCronograma> Reidratar(
        (Guid Id, ChaveLocal Chave) identidade,
        OrigemDoTipoDeFase origem,
        DecisoesDeCronogramaDaFase decisoes,
        PublicacoesDaFase publicacoes,
        IReadOnlyList<BancaRequerida> bancas) =>
        Result<FaseCronograma>.Success(FaseCronograma.Reidratar(identidade.Chave, identidade.Id, origem, decisoes, publicacoes, bancas));

    /// <summary>
    /// A unidade que responde pela fase, congelada por valor: <c>null</c> enquanto a fase não a
    /// definiu, ou o objeto <c>{origemId, codigo, sigla, nome}</c>.
    /// </summary>
    internal static UnidadeResponsavelSnapshot? LerUnidadeResponsavel(LeitorEnvelope leitor, JsonObject faseItem, string pathPai)
    {
        JsonObject? unidade = leitor.ObjetoOpcional(faseItem, "unidadeResponsavel", pathPai);
        if (unidade is null || leitor.Falhou)
        {
            return null;
        }

        string path = $"{pathPai}.unidadeResponsavel";
        leitor.ExigirChaves(unidade, path, "origemId", "codigo", "sigla", "nome");
        Guid origemId = leitor.Identificador(unidade, "origemId", path);
        string codigo = leitor.TextoNaoVazio(unidade, "codigo", path, LimitesDoEnvelope.UnidadeAdministradoraCodigo);
        string sigla = leitor.TextoNaoVazio(unidade, "sigla", path, LimitesDoEnvelope.UnidadeAdministradoraSigla);
        string nome = leitor.TextoNaoVazio(unidade, "nome", path, LimitesDoEnvelope.UnidadeAdministradoraNome);
        return leitor.Falhou ? null : new UnidadeResponsavelSnapshot(origemId, codigo, sigla, nome);
    }

    /// <summary>
    /// Os produtos que a fase publica. O <c>id</c> é congelado e reidratado — é contra ele
    /// que o ato publicado resolverá, de volta, a configuração de recurso que lhe
    /// corresponde.
    /// </summary>
    internal static List<ProdutoDaFase> LerProdutosDaFase(LeitorEnvelope leitor, JsonObject faseItem, string pathPai)
    {
        JsonArray array = leitor.Array(faseItem, "publicacoesPrevistas", pathPai);
        List<ProdutoDaFase> produtos = [];
        for (int i = 0; !leitor.Falhou && i < array.Count; i++)
        {
            ProdutoDaFase? produto = LerProduto(leitor, leitor.ItemObjeto(array, i, $"{pathPai}.publicacoesPrevistas"), $"{pathPai}.publicacoesPrevistas[{i}]");
            if (produto is not null)
            {
                produtos.Add(produto);
            }
        }

        return leitor.Falhou ? [] : produtos;
    }

    private static ProdutoDaFase? LerProduto(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(item, path, ["id", "atoCodigo", "papel", .. BancasDaPublicacaoPrevistaNoEnvelope.ChavesDaVersao(leitor.SchemaVersion)]);
        Guid? id = leitor.Identificador(item, "id", path);
        string atoCodigo = leitor.TextoNaoVazio(item, "atoCodigo", path, LimitesDoEnvelope.TipoAtoCodigo);
        PapelDaPublicacaoPrevista? papel = leitor.CodigoDeContratoOpcional<PapelDaPublicacaoPrevista>(item, "papel", path);
        BancasCongeladasDaPublicacaoPrevista bancas = BancasDaPublicacaoPrevistaNoEnvelope.Ler(leitor, item, path);

        return leitor.Falhou ? null : ProdutoDaFase.Reidratar(id!.Value, atoCodigo, papel, bancas);
    }

    internal static BancasLidas<BancaRequerida> LerBancasRequeridas(LeitorEnvelope leitor, JsonObject faseItem, string pathPai) =>
        BancasLidas<BancaRequerida>.Ler(leitor, leitor.Array(faseItem, "bancasRequeridas", pathPai), $"{pathPai}.bancasRequeridas", LerBancaRequerida);

    private static (BancaRequerida, BancaLida)? LerBancaRequerida(LeitorEnvelope leitor, JsonObject item, string path)
    {
        leitor.ExigirChaves(item, path, ChavesDaBancaNoEnvelope.DaFase(leitor.SchemaVersion));
        BancaLida? lida = BancaLida.Ler(leitor, item, path);
        IReadOnlyList<CategoriaJulgada> atendidos = lida is null ? [] : LeituraDosPrazosDeRecurso.LerCandidatosAtendidos(leitor, item, path);

        if (leitor.Falhou || lida is null)
        {
            return null;
        }

        BancaRequerida banca = BancaRequerida.ReconstruirDosDadosSalvos(lida.Chave, lida.Id, lida.Tipo, atendidos, lida.Regra, lida.ConsequenciaDaAusencia);
        banca.RestaurarDeclaracoes(lida.DeclaracoesOpcionais.ParaBanca());

        return (banca, lida);
    }
}
