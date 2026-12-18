namespace Unifesspa.UniPlus.Configuracao.Domain.Services;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;
using Unifesspa.UniPlus.Configuracao.Domain.Enums;
using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;

/// <summary>
/// O catálogo contra o qual as regras padrão de um derivado são conferidas: os dados, com os seus
/// valores e as regras padrão dos outros derivados, e as precedências entre fases.
/// </summary>
public sealed record CatalogoDeDados(IReadOnlyCollection<DadoCandidato> Dados, IReadOnlyCollection<PrecedenciaFase> Precedencias);

/// <summary>
/// Confere as regras padrão de um derivado por regra contra o catálogo (ADR-0136). Cada regra cita
/// só dado que o predicado sabe avaliar, com operador e valor do domínio dele; o derivado não resolve
/// antes das suas dependências nem protege menos que elas; o catálogo não fecha ciclo entre
/// derivados; e desativar um dado ou um valor recusa só a citação nova. As recusas se acumulam
/// (ADR-0125), cada uma no índice da regra que a causou.
/// </summary>
public static class ValidadorRegrasPadrao
{
    private delegate void Recusa(string campo, string codigo, string mensagem, string? origem = null);

    private sealed record ContextoDaConferencia(Dictionary<string, DadoCandidato> Dados,
        Dictionary<string, DescritorDadoCandidato> Vocabulario, Dictionary<string, DominioDeValores> Dominios,
        ListasVaziasJaGravadas ListasVazias);

    public static Result Validar(DadoCandidato derivado, IReadOnlyList<RegraPadraoLida> regras, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(derivado);
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(catalogo);

        return Conferir(derivado, regras, catalogo);
    }

    private static Result Conferir(DadoCandidato derivado, IReadOnlyList<RegraPadraoLida> regras, CatalogoDeDados catalogo)
    {
        Dictionary<string, DadoCandidato> dados = catalogo.Dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        List<FieldError> erros = [];
        void Recusar(string campo, string codigo, string mensagem, string? origem = null) =>
            erros.Add(new(campo, new DomainError(codigo, mensagem), origem ?? campo));

        ConferirPredicados(derivado, derivado.Codigo, regras, catalogo, erros);
        ConferirVinculosNovos(derivado, regras, dados, Recusar);
        ConferirEstrutura(derivado, regras, Recusar);
        ConferirCiclo(derivado, regras, dados.Values, Recusar);
        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    public static IReadOnlyList<FieldError> ConferirCitacoesDoPedido(
        string? codigoDoDerivado, IReadOnlyList<RegraPadraoLida> regras, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(catalogo);
        List<FieldError> erros = [];
        ConferirPredicados(null, codigoDoDerivado, regras, catalogo, erros);
        return erros;
    }

    private static void ConferirPredicados(DadoCandidato? derivado, string? codigoDoDerivado,
        IReadOnlyList<RegraPadraoLida> regras, CatalogoDeDados catalogo, List<FieldError> erros)
    {
        Dictionary<string, DadoCandidato> dados = catalogo.Dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        ContextoDaConferencia contexto = new(dados, VocabularioDoCatalogo.Descritores(dados.Values),
            VocabularioDoCatalogo.DominiosDinamicos(dados.Values),
            ListasVaziasJaGravadas.De(derivado?.RegrasPadrao.SelectMany(static r => r.Quando.NasPosicoes.Select(static p => p.Condicao)) ?? []));
        for (int i = 0; i < regras.Count; i++)
        {
            if (regras[i].Quando is not null)
            {
                ConferirRegra(derivado, codigoDoDerivado, regras[i], catalogo, contexto, $"regras[{i}]", erros);
            }
        }
    }

    private static void ConferirRegra(DadoCandidato? derivado, string? codigoDoDerivado, RegraPadraoLida regra,
        CatalogoDeDados catalogo, ContextoDaConferencia contexto, string campo, List<FieldError> erros)
    {
        void Recusar(string caminho, string codigo, string mensagem, string? origem = null) =>
            erros.Add(new(caminho, new DomainError(codigo, mensagem), origem ?? caminho));
        PredicadoDnf quando = regra.Quando!;
        HashSet<string> naoCitaveis = ConferirDependencias(derivado, codigoDoDerivado, quando, catalogo, contexto, campo, Recusar);
        erros.AddRange(RecusasDasCondicoes(quando, contexto, naoCitaveis, campo));
    }

    private static IEnumerable<FieldError> RecusasDasCondicoes(PredicadoDnf quando,
        ContextoDaConferencia contexto, HashSet<string> naoCitaveis, string campo)
    {
        Dictionary<(int, int), string> dadosPorPosicao = quando.NasPosicoes.ToDictionary(p => (p.Clausula, p.Posicao), p => p.Condicao.Dado);
        return PredicadoDnfValidador.ConferirCondicoes(quando, contexto.Vocabulario, dominiosDinamicos: contexto.Dominios, listasVaziasJaGravadas: contexto.ListasVazias)
            .Where(recusa => !naoCitaveis.Contains(dadosPorPosicao[(recusa.Clausula, recusa.Condicao)]))
            .Select(recusa => recusa.NoPredicado.NoCaminhoDe($"{campo}.quando") with
            { Origem = $"{campo}.{recusa.NaCondicao.Origem}" });
    }

    private static HashSet<string> ConferirDependencias(
        DadoCandidato? derivado, string? codigoDoDerivado, PredicadoDnf quando, CatalogoDeDados catalogo,
        ContextoDaConferencia contexto, string campo, Recusa recusar)
    {
        HashSet<string> naoCitaveis = new(StringComparer.Ordinal);
        IEnumerable<string> citados = quando.DadosCitados.Where(c => c != codigoDoDerivado && contexto.Dados.ContainsKey(c));
        foreach (string citado in citados)
        {
            bool naoCitavel = !contexto.Vocabulario.ContainsKey(citado);
            ConferirDependencia(derivado, contexto.Dados[citado], catalogo.Precedencias, campo, naoCitavel, recusar);
            if (naoCitavel)
            {
                naoCitaveis.Add(citado);
            }
        }

        return naoCitaveis;
    }

    private static void ConferirDependencia(
        DadoCandidato? derivado, DadoCandidato dependencia, IReadOnlyCollection<PrecedenciaFase> precedencias,
        string campo, bool naoCitavel, Recusa recusar)
    {
        if (naoCitavel)
        {
            recusar(campo, DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel,
                "O dado não pode ser citado em regra: texto, data, endereço, dado de membro de grupo e categórico sem valores não entram em predicado.", $"{campo}.{dependencia.Codigo}");
        }

        if (derivado is not null)
        {
            ConferirProtecaoEFase(derivado, dependencia, precedencias, campo, recusar);
        }
    }

    private static void ConferirProtecaoEFase(DadoCandidato derivado, DadoCandidato dependencia,
        IReadOnlyCollection<PrecedenciaFase> precedencias, string campo, Recusa recusar)
    {
        if (derivado.ClassificacaoProtecao < dependencia.ClassificacaoProtecao)
        {
            recusar(campo, DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia,
                "O derivado revela o que se sabe do dado citado e não pode ter proteção de dados mais fraca que a dele.", $"{campo}.{dependencia.Codigo}");
        }

        ConferirPrecedencia(derivado, dependencia, precedencias, campo, recusar);
    }

    private static void ConferirPrecedencia(DadoCandidato derivado, DadoCandidato dependencia,
        IReadOnlyCollection<PrecedenciaFase> precedencias, string campo, Recusa recusar)
    {
        string citado = dependencia.Codigo;
        if (Precede(derivado.PontoResolucao, dependencia.PontoResolucao, precedencias))
        {
            recusar(campo, DadoCandidatoErrorCodes.PontoResolucaoAnteriorADependencia,
                $"O derivado resolve em {derivado.PontoResolucao}, antes do dado citado, que só é conhecido em {dependencia.PontoResolucao}.", $"{campo}.{citado}");
        }
    }

    /// <summary>
    /// Desativar recusa só vínculo novo: a regra que já citava o dado ou o valor desativado, ou já
    /// contribuía o valor, continua aceita quando as regras são regravadas.
    /// </summary>
    private static void ConferirVinculosNovos(DadoCandidato derivado, IReadOnlyList<RegraPadraoLida> regras,
        Dictionary<string, DadoCandidato> dados, Recusa recusar)
    {
        VinculosDeDados existentes = Vinculos(derivado.Codigo, RegraPadraoLida.DasGravadas(derivado.RegrasPadrao));
        for (int i = 0; i < regras.Count; i++)
        {
            string campo = $"regras[{i}]";
            VinculosDeDados propostos = Vinculos(derivado.Codigo, [regras[i]]);
            ConferirDadosDesativados(campo, existentes, propostos, dados, recusar);
            ConferirValoresDesativados(campo, existentes, propostos, dados, recusar);
        }
    }

    private static void ConferirDadosDesativados(string campo, VinculosDeDados existentes, VinculosDeDados propostos,
        Dictionary<string, DadoCandidato> dados, Recusa recusar)
    {
        IEnumerable<string> dadosDesativados = propostos.Dados
            .Where(f => !existentes.Dados.Contains(f) && dados.TryGetValue(f, out DadoCandidato? citado) && !citado.Ativo)
            .Order(StringComparer.Ordinal);
        foreach (string dado in dadosDesativados)
        {
            recusar(campo, DadoCandidatoErrorCodes.RegraCitaDadoDesativado,
                "O dado está desativado e não aceita citação nova.", $"{campo}.{dado}");
        }

    }

    private static void ConferirValoresDesativados(string campo, VinculosDeDados existentes, VinculosDeDados propostos,
        Dictionary<string, DadoCandidato> dados, Recusa recusar)
    {
        IEnumerable<(string Dado, string Valor)> valoresDesativados = propostos.Valores
            .Where(v => !existentes.Valores.Contains(v) && ValorDesativado(dados, v.Dado, v.Valor))
            .OrderBy(static v => v.Dado, StringComparer.Ordinal).ThenBy(static v => v.Valor, StringComparer.Ordinal);
        foreach ((string dado, string valor) in valoresDesativados)
        {
            recusar(campo, DadoCandidatoErrorCodes.RegraCitaValorDesativado,
                "O valor do dado está desativado e não aceita citação nova.", $"{campo}.{dado}.{valor}");
        }
    }

    internal static bool ValorDesativado(Dictionary<string, DadoCandidato> dados, string dado, string valor) =>
        dados.TryGetValue(dado, out DadoCandidato? citado)
        && VocabularioDoCatalogo.ValoresDe(citado, dados).Any(v => v.Codigo == valor && !v.Ativo);

    /// <summary>
    /// A forma de cada regra: a do booleano não contribui código, a do categórico contribui só os
    /// valores dele, e nenhuma cita o derivado.
    /// </summary>
    private static void ConferirEstrutura(
        DadoCandidato derivado, IReadOnlyList<RegraPadraoLida> regras, Recusa recusar)
    {
        string[] dominio = [.. derivado.ValoresDominioDeclarados.Select(static v => v.Codigo)];
        for (int i = 0; i < regras.Count; i++)
        {
            string[] citados = [.. regras[i].Quando?.DadosCitados ?? []];
            Result<DerivacaoDoDado>? estrutura = ConferirEstruturaDaRegra(derivado, regras[i].Montada, citados, dominio);
            if (estrutura is { IsFailure: true })
            {
                foreach (FieldError erro in estrutura.Errors)
                {
                    recusar($"regras[{i}]", erro.Error.Code, erro.Error.Message);
                }
            }
        }
    }

    private static Result<DerivacaoDoDado>? ConferirEstruturaDaRegra(
        DadoCandidato derivado, RegraDerivacao? montada, string[] citados, string[] dominio) =>
        montada is null
            ? DerivacaoDoDado.RecusaDeAutorreferencia(derivado.Codigo, citados)
            : derivado.Dominio == TipoDoDado.SimOuNao
                ? DerivacaoDoDado.CriarBooleana(derivado.Codigo, [montada], citados)
                : DerivacaoDoDado.Criar(derivado.Codigo, [montada], citados, dominio);

    /// <summary>
    /// O grafo das regras padrão do catálogo, com as novas no lugar das do derivado, não pode ter
    /// ciclo: um derivado nunca resolveria esperando por outro que espera por ele.
    /// </summary>
    private static void ConferirCiclo(
        DadoCandidato derivado,
        IReadOnlyList<RegraPadraoLida> regras,
        IEnumerable<DadoCandidato> dados,
        Recusa recusar)
    {
        Dictionary<string, IReadOnlyCollection<string>> citacoes = new(StringComparer.Ordinal);
        foreach (DadoCandidato dado in dados.Where(f => f.RegrasPadrao.Count > 0 && f.Codigo != derivado.Codigo))
        {
            citacoes[dado.Codigo] = Citados(RegraPadraoLida.DasGravadas(dado.RegrasPadrao));
        }

        // A autorreferência é recusada pela estrutura; aqui fica o ciclo entre derivados distintos.
        citacoes[derivado.Codigo] = [.. Citados(regras).Where(c => c != derivado.Codigo)];

        if (GrafoDeDados.DetectarCiclo(citacoes) is { } ciclo)
        {
            recusar("regras", DadoCandidatoErrorCodes.CicloEntreDerivados,
                $"As regras fecham um ciclo entre derivados: {string.Join(" → ", ciclo)}.");
        }
    }

    private static HashSet<string> Citados(IEnumerable<RegraPadraoLida> regras) =>
        new(regras.SelectMany(static r => r.Quando?.DadosCitados ?? []), StringComparer.Ordinal);

    private static VinculosDeDados Vinculos(string derivado, IEnumerable<RegraPadraoLida> regras)
    {
        RegraPadraoLida[] lista = [.. regras];
        return VinculosDeDados.De(
            [],
            lista.SelectMany(static r => r.Quando?.Clausulas.SelectMany(static c => c.Condicoes) ?? []).Select(static c => (c.Dado, c.Valor)),
            lista.Where(static r => r.Montada?.Contribui is not null).Select(r => (derivado, r.Montada!.Contribui!)));
    }

    /// <summary>
    /// A fase <paramref name="fase"/> vem antes de <paramref name="outra"/> quando há caminho de
    /// precedência de uma à outra.
    /// </summary>
    internal static bool Precede(string fase, string outra, IReadOnlyCollection<PrecedenciaFase> precedencias)
    {
        if (string.Equals(fase, outra, StringComparison.Ordinal))
        {
            return false;
        }

        return ExisteCaminho(fase, outra, precedencias);
    }

    private static bool ExisteCaminho(string fase, string outra, IReadOnlyCollection<PrecedenciaFase> precedencias)
    {
        ILookup<string, string> sucessoras = precedencias.ToLookup(
            static p => p.AntecessoraCodigo, static p => p.SucessoraCodigo, StringComparer.Ordinal);
        HashSet<string> visitadas = new(StringComparer.Ordinal) { fase };
        Queue<string> fila = new([fase]);
        while (fila.TryDequeue(out string? atual))
        {
            if (VisitarSucessoras(sucessoras[atual], outra, visitadas, fila))
            {
                return true;
            }
        }

        return false;
    }
    private static bool VisitarSucessoras(IEnumerable<string> sucessoras, string outra, HashSet<string> visitadas, Queue<string> fila)
    {
        foreach (string proxima in sucessoras)
        {
            if (string.Equals(proxima, outra, StringComparison.Ordinal))
            {
                return true;
            }

            if (visitadas.Add(proxima))
            {
                fila.Enqueue(proxima);
            }
        }

        return false;
    }

}
