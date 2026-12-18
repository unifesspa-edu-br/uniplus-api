namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// Confere a regra de aplicabilidade de uma modalidade contra o catálogo de dados (ADR-0144). A regra
/// cita só dado que o predicado sabe avaliar, com operador e valor do domínio dele; só dado conhecido
/// até a inscrição, porque a modalidade se decide nela; e nada que dependa da própria
/// modalidade. Desativar um dado ou um valor recusa só a citação nova. As recusas se acumulam
/// (ADR-0125), apontando a condição ou a regra inteira.
/// </summary>
public static class ConferenciaDaRegraDeAplicabilidade
{
    private const string Campo = "regraDeAplicabilidade";

    public static IReadOnlyList<FieldError> Conferir(PredicadoDnf regra, PredicadoDnf? vigente, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(catalogo);

        return ConferirRegra(regra, Vinculos(vigente), catalogo, ListasVaziasJaGravadas.De(vigente?.NasPosicoes.Select(static p => p.Condicao) ?? []));
    }

    public static IReadOnlyList<FieldError> ConferirSemARegraVigente(PredicadoDnf regra, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(regra);
        ArgumentNullException.ThrowIfNull(catalogo);
        return ConferirRegra(regra, null, catalogo, ListasVaziasJaGravadas.Nenhuma);
    }

    private static List<FieldError> ConferirRegra(PredicadoDnf regra, VinculosDeDados? existentes, CatalogoDeDados catalogo, ListasVaziasJaGravadas listas)
    {
        Dictionary<string, DadoCandidato> dados = catalogo.Dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        Dictionary<string, DescritorDadoCandidato> vocabulario = VocabularioDoCatalogo.Descritores(dados.Values);
        List<FieldError> erros = [];
        void Recusar(string campo, string codigo, string mensagem, string origem) =>
            erros.Add(new(campo, new DomainError(codigo, mensagem), origem));

        HashSet<(int Clausula, int Posicao)> naoCitaveis = ConferirDados(regra, catalogo, dados, vocabulario, existentes, Recusar);
        ConferirPredicado(regra, dados, vocabulario, naoCitaveis, Recusar, listas);
        if (existentes is not null) ConferirValores(regra, dados, existentes, Recusar);
        ConferirCiclo(regra, dados.Values, Recusar);
        return erros;
    }

    private static IEnumerable<(int Clausula, int Posicao, CondicaoDnf Condicao)> CondicoesNoPedido(PredicadoDnf regra) =>
        regra.NasPosicoes.Select(static posicao => (posicao.Clausula, posicao.Posicao, posicao.Condicao));

    private static void ConferirPredicado(
        PredicadoDnf regra, Dictionary<string, DadoCandidato> dados,
        Dictionary<string, DescritorDadoCandidato> vocabulario, HashSet<(int Clausula, int Posicao)> naoCitaveis,
        Action<string, string, string, string> recusar, ListasVaziasJaGravadas listas)
    {
        foreach (RecusaDaCondicao recusa in PredicadoDnfValidador.ConferirCondicoes(
            regra, vocabulario, dominiosDinamicos: VocabularioDoCatalogo.DominiosDinamicos(dados.Values), listasVaziasJaGravadas: listas))
        {
            if (naoCitaveis.Contains((recusa.Clausula, recusa.Condicao))) continue;
            FieldError erro = recusa.NoPredicado.NoCaminhoDe(Campo);
            recusar(erro.Field!, erro.Error.Code, erro.Error.Message, erro.Origem!);
        }
    }

    private static void ConferirCiclo(PredicadoDnf regra, IEnumerable<DadoCandidato> dados, Action<string, string, string, string> recusar)
    {
        if (CicloComAModalidade(regra, dados) is { } ciclo)
        {
            recusar(Campo, ModalidadeErrorCodes.RegraDependeDaModalidade,
                $"A regra depende da própria modalidade de concorrência: {string.Join(" → ", ciclo)}.", Campo);
        }
    }

    private static HashSet<(int Clausula, int Posicao)> ConferirDados(
        PredicadoDnf regra, CatalogoDeDados catalogo, Dictionary<string, DadoCandidato> dados,
        Dictionary<string, DescritorDadoCandidato> vocabulario, VinculosDeDados? existentes,
        Action<string, string, string, string> recusar)
    {
        HashSet<(int Clausula, int Posicao)> naoCitaveis = [];
        foreach ((int clausula, int posicao, CondicaoDnf condicao) in CondicoesNoPedido(regra))
        {
            if (!dados.TryGetValue(condicao.Dado, out DadoCandidato? dado))
                continue;
            bool naoCitavel = !vocabulario.ContainsKey(condicao.Dado);
            ConferirDado($"{Campo}[{clausula}][{posicao}].dado", dado, naoCitavel, existentes, catalogo.Precedencias, recusar);
            if (naoCitavel) naoCitaveis.Add((clausula, posicao));
        }
        return naoCitaveis;
    }

    private static void ConferirDado(
        string campo, DadoCandidato dado, bool naoCitavel, VinculosDeDados? existentes,
        IReadOnlyCollection<PrecedenciaFase> precedencias, Action<string, string, string, string> recusar)
    {
        if (naoCitavel)
            recusar(campo, ModalidadeErrorCodes.RegraCitaDadoNaoCitavel,
                "O dado não pode ser citado em regra: texto, data, endereço, dado de membro de grupo e categórico sem valores não entram em predicado.", dado.Codigo);
        if (existentes is not null && !dado.Ativo && !existentes.Dados.Contains(dado.Codigo))
            recusar(campo, ModalidadeErrorCodes.RegraCitaDadoDesativado, "O dado está desativado e não aceita citação nova.", dado.Codigo);
        if (!ConhecidoAteAInscricao(dado.PontoResolucao, precedencias))
            recusar(campo, ModalidadeErrorCodes.RegraCitaDadoPosteriorAInscricao,
                $"O dado só é conhecido em {dado.PontoResolucao}, que não antecede a inscrição, em que a modalidade se decide.", dado.Codigo);
    }

    private static void ConferirValores(
        PredicadoDnf regra, Dictionary<string, DadoCandidato> dados, VinculosDeDados existentes,
        Action<string, string, string, string> recusar)
    {
        foreach ((int clausula, int posicao, CondicaoDnf condicao) in CondicoesNoPedido(regra))
        {
            string[] valores = [.. VinculosDeDados.De([], [(condicao.Dado, condicao.Valor)]).Valores
                .Where(v => !existentes.Valores.Contains(v) && ValidadorRegrasPadrao.ValorDesativado(dados, v.Dado, v.Valor))
                .Select(static v => v.Valor).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
            if (valores.Length > 0)
                recusar($"{Campo}[{clausula}][{posicao}].valor", ModalidadeErrorCodes.RegraCitaValorDesativado,
                    "O valor do dado está desativado e não aceita citação nova.", $"{condicao.Dado}.{string.Join(",", valores)}");
        }
    }

    private static bool ConhecidoAteAInscricao(string ponto, IReadOnlyCollection<PrecedenciaFase> precedencias) =>
        string.Equals(ponto, TipoFaseCatalogo.CodigoInscricao, StringComparison.Ordinal)
        || ValidadorRegrasPadrao.Precede(ponto, TipoFaseCatalogo.CodigoInscricao, precedencias);

    /// <summary>
    /// A modalidade é a união das regras das modalidades ofertadas, então a regra que cita a modalidade,
    /// ou um derivado cujas regras padrão chegam a ela, nunca resolveria.
    /// </summary>
    private static IReadOnlyList<string>? CicloComAModalidade(PredicadoDnf regra, IEnumerable<DadoCandidato> dados)
    {
        Dictionary<string, IReadOnlyCollection<string>> citacoes = new(StringComparer.Ordinal);
        foreach (DadoCandidato dado in dados.Where(static f => f.RegrasPadrao.Count > 0 && f.Codigo != ModalidadeDoCandidato.Dado))
        {
            citacoes[dado.Codigo] = [.. dado.RegrasPadrao.SelectMany(static r => r.DadosCitados).Distinct(StringComparer.Ordinal)];
        }

        citacoes[ModalidadeDoCandidato.Dado] = regra.DadosCitados;
        return GrafoDeDados.DetectarCiclo(citacoes);
    }

    private static VinculosDeDados Vinculos(PredicadoDnf? predicado) =>
        VinculosDeDados.De(
            [],
            (predicado?.Clausulas ?? []).SelectMany(static c => c.Condicoes).Select(static c => (c.Dado, c.Valor)));
}
