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

    public static Result Validar(DadoCandidato derivado, IReadOnlyList<RegraDerivacao> regras, CatalogoDeDados catalogo)
    {
        ArgumentNullException.ThrowIfNull(derivado);
        ArgumentNullException.ThrowIfNull(regras);
        ArgumentNullException.ThrowIfNull(catalogo);

        return Conferir(derivado, regras, catalogo);
    }

    private static Result Conferir(DadoCandidato derivado, IReadOnlyList<RegraDerivacao> regras, CatalogoDeDados catalogo)
    {
        Dictionary<string, DadoCandidato> dados = catalogo.Dados.ToDictionary(static f => f.Codigo, StringComparer.Ordinal);
        Dictionary<string, DescritorDadoCandidato> vocabulario = VocabularioDoCatalogo.Descritores(dados.Values);
        Dictionary<string, DominioDeValores> dominios = VocabularioDoCatalogo.DominiosDinamicos(dados.Values);
        List<FieldError> erros = [];
        void Recusar(string campo, string codigo, string mensagem, string? origem = null) =>
            erros.Add(new(campo, new DomainError(codigo, mensagem), origem ?? campo));

        ConferirPredicados(derivado, regras, catalogo, dados, vocabulario, dominios, erros);

        ConferirVinculosNovos(derivado, regras, dados, Recusar);
        ConferirEstrutura(derivado, regras, Recusar);
        ConferirCiclo(derivado, regras, dados.Values, Recusar);
        return erros.Count > 0 ? Result.ValidationFailure(erros) : Result.Success();
    }

    private static void ConferirPredicados(DadoCandidato derivado, IReadOnlyList<RegraDerivacao> regras,
        CatalogoDeDados catalogo, Dictionary<string, DadoCandidato> dados, Dictionary<string, DescritorDadoCandidato> vocabulario,
        Dictionary<string, DominioDeValores> dominios, List<FieldError> erros)
    {
        void Recusar(string campo, string codigo, string mensagem, string? origem = null) =>
            erros.Add(new(campo, new DomainError(codigo, mensagem), origem ?? campo));
        for (int i = 0; i < regras.Count; i++)
        {
            string campo = $"regras[{i}]";
            HashSet<string> naoCitaveis = ConferirDependencias(derivado, regras[i], catalogo, dados, vocabulario, campo, Recusar);
            PredicadoDnf quando = regras[i].Quando;
            erros.AddRange(PredicadoDnfValidador.ConferirCondicoes(quando, vocabulario, dominiosDinamicos: dominios)
                .Where(recusa => !naoCitaveis.Contains(quando.NasPosicoes.First(posicao => posicao.Clausula == recusa.Clausula && posicao.Posicao == recusa.Condicao).Condicao.Dado))
                .Select(recusa => recusa.NoPredicado.NoCaminhoDe($"{campo}.quando") with
                { Origem = $"{campo}.{recusa.NaCondicao.Origem}" }));
        }
    }

    private static HashSet<string> ConferirDependencias(
        DadoCandidato derivado, RegraDerivacao regra, CatalogoDeDados catalogo,
        Dictionary<string, DadoCandidato> dados, Dictionary<string, DescritorDadoCandidato> vocabulario,
        string campo, Recusa recusar)
    {
        HashSet<string> naoCitaveis = new(StringComparer.Ordinal);
        foreach (string citado in regra.DadosCitados)
        {
            if (dados.TryGetValue(citado, out DadoCandidato? dependencia)
                && !string.Equals(citado, derivado.Codigo, StringComparison.Ordinal))
            {
                bool naoCitavel = !vocabulario.ContainsKey(citado);
                ConferirDependencia(derivado, dependencia, catalogo.Precedencias, campo, naoCitavel, recusar);
                if (naoCitavel) naoCitaveis.Add(citado);
            }
        }

        return naoCitaveis;
    }

    private static void ConferirDependencia(
        DadoCandidato derivado, DadoCandidato dependencia, IReadOnlyCollection<PrecedenciaFase> precedencias,
        string campo, bool naoCitavel, Recusa recusar)
    {
        string citado = dependencia.Codigo;
        if (naoCitavel)
        {
            recusar(campo, DadoCandidatoErrorCodes.RegraCitaDadoNaoCitavel,
                "O dado não pode ser citado em regra: texto, data, endereço, dado de membro de grupo e categórico sem valores não entram em predicado.", $"{campo}.{citado}");
        }

        if (derivado.ClassificacaoProtecao < dependencia.ClassificacaoProtecao)
        {
            recusar(campo, DadoCandidatoErrorCodes.ClassificacaoAbaixoDaDependencia,
                "O derivado revela o que se sabe do dado citado e não pode ter proteção de dados mais fraca que a dele.", $"{campo}.{citado}");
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
    private static void ConferirVinculosNovos(
        DadoCandidato derivado,
        IReadOnlyList<RegraDerivacao> regras,
        Dictionary<string, DadoCandidato> dados,
        Recusa recusar)
    {
        VinculosDeDados existentes = Vinculos(derivado.Codigo, derivado.RegrasPadrao);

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
        DadoCandidato derivado, IReadOnlyList<RegraDerivacao> regras, Recusa recusar)
    {
        string[] dominio = [.. derivado.ValoresDominioDeclarados.Select(static v => v.Codigo)];
        for (int i = 0; i < regras.Count; i++)
        {
            string[] citados = [.. regras[i].DadosCitados.Distinct(StringComparer.Ordinal)];
            Result<DerivacaoDoDado> estrutura = derivado.Dominio == TipoDoDado.SimOuNao
                ? DerivacaoDoDado.CriarBooleana(derivado.Codigo, [regras[i]], citados)
                : DerivacaoDoDado.Criar(derivado.Codigo, [regras[i]], citados, dominio);
            if (estrutura.IsFailure)
            {
                recusar($"regras[{i}]", estrutura.Error!.Code, estrutura.Error.Message);
            }
        }
    }

    /// <summary>
    /// O grafo das regras padrão do catálogo, com as novas no lugar das do derivado, não pode ter
    /// ciclo: um derivado nunca resolveria esperando por outro que espera por ele.
    /// </summary>
    private static void ConferirCiclo(
        DadoCandidato derivado,
        IReadOnlyList<RegraDerivacao> regras,
        IEnumerable<DadoCandidato> dados,
        Recusa recusar)
    {
        Dictionary<string, IReadOnlyCollection<string>> citacoes = new(StringComparer.Ordinal);
        foreach (DadoCandidato dado in dados.Where(f => f.RegrasPadrao.Count > 0 && f.Codigo != derivado.Codigo))
        {
            citacoes[dado.Codigo] = Citados(dado.RegrasPadrao);
        }

        // A autorreferência é recusada pela estrutura; aqui fica o ciclo entre derivados distintos.
        citacoes[derivado.Codigo] = [.. Citados(regras).Where(c => c != derivado.Codigo)];

        if (GrafoDeDados.DetectarCiclo(citacoes) is { } ciclo)
        {
            recusar("regras", DadoCandidatoErrorCodes.CicloEntreDerivados,
                $"As regras fecham um ciclo entre derivados: {string.Join(" → ", ciclo)}.");
        }
    }

    private static HashSet<string> Citados(IEnumerable<RegraDerivacao> regras) =>
        new(regras.SelectMany(static r => r.DadosCitados), StringComparer.Ordinal);

    private static VinculosDeDados Vinculos(string derivado, IEnumerable<RegraDerivacao> regras)
    {
        RegraDerivacao[] lista = [.. regras];
        return VinculosDeDados.De(
            [],
            lista.SelectMany(static r => r.Quando.Clausulas.SelectMany(static c => c.Condicoes)).Select(static c => (c.Dado, c.Valor)),
            lista.Where(static r => r.Contribui is not null).Select(r => (derivado, r.Contribui!)));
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
