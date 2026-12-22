namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ConferenciaDasRegrasDeComprovacaoDaRetificacao
{
    private const string ListaDasRegras = AlteracoesDoDocumento.PonteiroDasRegrasDeComprovacao;

    internal static IReadOnlyList<FieldError> Conferir(IReadOnlyList<RegraDeComprovacaoNoDocumento> daBase,
        IReadOnlyList<RegraDeComprovacaoNoDocumento> enviadas, AlteracoesDoDocumento alteracoes,
        IReadOnlySet<string> recusadas, ExigenciasDeclaradas exigencias, AndamentoDasFases andamento)
    {
        HashSet<string> retiradas = alteracoes.ChavesDasExigencias(TipoDaAlteracao.ParteRetirada);
        HashSet<string> incluidas = alteracoes.ChavesDasExigencias(TipoDaAlteracao.ParteIncluida);
        HashSet<string> ignoradasNaBase = retiradas.Union(recusadas, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        HashSet<string> ignoradasNoEnvio = incluidas.Union(recusadas, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        RegraDeComprovacaoNoDocumento[] baseProjetada = Projetar(daBase, ignoradasNaBase);
        RegraDeComprovacaoNoDocumento[] envioProjetado = Projetar(enviadas, ignoradasNoEnvio);
        string? divergencia = Comparar(baseProjetada, envioProjetado, enviadas, incluidas, recusadas, ListaDasRegras);
        return [.. RecusasDeFases(daBase, enviadas, retiradas, exigencias, andamento, ListaDasRegras),
            .. (divergencia is null ? [] : new[] { Recusa(divergencia, RetificacaoErrorCodes.AlteracaoAindaNaoAceita) })];
    }

    private static RegraDeComprovacaoNoDocumento[] Projetar(IReadOnlyList<RegraDeComprovacaoNoDocumento> regras, IReadOnlySet<string> ignoradas) =>
        [.. regras.Select(regra => Projetar(regra, ignoradas)).OfType<RegraDeComprovacaoNoDocumento>()];

    private static RegraDeComprovacaoNoDocumento? Projetar(RegraDeComprovacaoNoDocumento regra, IReadOnlySet<string> ignoradas)
    {
        if (regra.Forma == FormaDeComprovacao.Documento && regra.ExigenciaChave is { } chave && ignoradas.Contains(chave)) return null;
        RegraDeComprovacaoNoDocumento[] itens = Projetar(regra.Itens, ignoradas);
        return regra.Itens.Count > 0 && itens.Length == 0 ? null : regra with { Itens = itens };
    }

    private static string? Comparar(IReadOnlyList<RegraDeComprovacaoNoDocumento> daBase,
        IReadOnlyList<RegraDeComprovacaoNoDocumento> enviadas, IReadOnlyList<RegraDeComprovacaoNoDocumento> originais,
        IReadOnlySet<string> incluidas, IReadOnlySet<string> recusadas, string caminho)
    {
        for (int indice = 0; indice < Math.Min(daBase.Count, enviadas.Count); indice++)
        {
            RegraDeComprovacaoNoDocumento nova = enviadas[indice];
            string ponto = $"{caminho}/{nova.PosicaoNoDocumento}";
            if (!Iguais(daBase[indice], nova)) return ponto;
            RegraDeComprovacaoNoDocumento original = originais.First(item => item.PosicaoNoDocumento == nova.PosicaoNoDocumento);
            string? diferenca = CompararItens(daBase[indice], nova, original, incluidas, recusadas, ponto);
            if (diferenca is not null) return diferenca;
        }
        if (enviadas.Count > daBase.Count) return $"{caminho}/{enviadas[daBase.Count].PosicaoNoDocumento}";
        return daBase.Count == enviadas.Count ? null : caminho;
    }

    private static string? CompararItens(RegraDeComprovacaoNoDocumento daBase, RegraDeComprovacaoNoDocumento enviada,
        RegraDeComprovacaoNoDocumento original, IReadOnlySet<string> incluidas, IReadOnlySet<string> recusadas, string caminho)
    {
        string lista = caminho + "/itens";
        HashSet<string> ignoradas = incluidas.Union(recusadas, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        string? adicionada = original.Itens.Where(item => Projetar(item, ignoradas) is null
                && item.ChavesCitadas().Any(chave => incluidas.Contains(chave) && !recusadas.Contains(chave)))
            .Select(item => $"{lista}/{item.PosicaoNoDocumento}").FirstOrDefault();
        string? diferente = Comparar(daBase.Itens, enviada.Itens, original.Itens, incluidas, recusadas, lista);
        if (adicionada is null) return diferente;
        if (diferente is null) return adicionada;
        return Posicao(diferente, lista) <= Posicao(adicionada, lista) ? diferente : adicionada;
    }

    private static int Posicao(string ponteiro, string lista)
    {
        string trecho = ponteiro.Length > lista.Length ? ponteiro[(lista.Length + 1)..].Split('/')[0] : "";
        return int.TryParse(trecho, out int posicao) ? posicao : int.MaxValue;
    }

    private static bool Iguais(RegraDeComprovacaoNoDocumento a, RegraDeComprovacaoNoDocumento b) =>
        a.Forma == b.Forma && a.ExigenciaChave == b.ExigenciaChave && Quantidade(a) == Quantidade(b)
        && a.GrupoDoFormularioParaRepeticao == b.GrupoDoFormularioParaRepeticao
        && a.CriterioDeDistincao == b.CriterioDeDistincao && a.DataReferencia == b.DataReferencia
        && a.ConsequenciaDoDescumprimento == b.ConsequenciaDoDescumprimento
        && PartesNoDocumentoEnviado.MesmasPartes(a.OcorrenciasEsperadas, b.OcorrenciasEsperadas, StringComparer.Ordinal.Equals)
        && PartesNoDocumentoEnviado.MesmasPartes(a.BasesLegais, b.BasesLegais, MesmaBaseLegal);

    // A posição só localiza a base legal no documento; a ordem delas não tem significado.
    private static bool MesmaBaseLegal(BaseLegalNoDocumento a, BaseLegalNoDocumento b) => a with { PosicaoNoDocumento = b.PosicaoNoDocumento } == b;

    private static int? Quantidade(RegraDeComprovacaoNoDocumento regra) =>
        regra.Forma is FormaDeComprovacao.Documento or FormaDeComprovacao.QuantidadeMinimaDeItens
            ? regra.QuantidadeMinima ?? RegraDeComprovacao.QuantidadeMinimaPadrao : regra.QuantidadeMinima;

    private static IEnumerable<FieldError> RecusasDeFases(IReadOnlyList<RegraDeComprovacaoNoDocumento> regras,
        IReadOnlyList<RegraDeComprovacaoNoDocumento> enviadas, IReadOnlySet<string> retiradas,
        ExigenciasDeclaradas exigencias, AndamentoDasFases andamento, string caminho)
    {
        foreach (RegraDeComprovacaoNoDocumento regra in regras.Where(static regra => regra.Forma != FormaDeComprovacao.Documento))
        {
            RegraDeComprovacaoNoDocumento? correspondente = GrupoCorrespondente(regra, enviadas, retiradas);
            string ponto = correspondente is null ? caminho : $"{caminho}/{correspondente.PosicaoNoDocumento}";
            if (regra.ChavesCitadas().Any(retiradas.Contains) && TemFaseConcluida(regra, exigencias, andamento))
                yield return Recusa(ponto, RetificacaoErrorCodes.FaseConcluidaAlterada);
            else if (correspondente is not null)
                foreach (FieldError recusa in RecusasDeFases(regra.Itens, correspondente.Itens, retiradas, exigencias, andamento, ponto + "/itens")) yield return recusa;
        }
    }

    private static RegraDeComprovacaoNoDocumento? GrupoCorrespondente(RegraDeComprovacaoNoDocumento regra,
        IReadOnlyList<RegraDeComprovacaoNoDocumento> enviadas, IReadOnlySet<string> retiradas)
    {
        HashSet<string> mantidas = regra.ChavesCitadas().Where(chave => !retiradas.Contains(chave)).ToHashSet(StringComparer.Ordinal);
        return enviadas.FirstOrDefault(item => item.Forma != FormaDeComprovacao.Documento && item.ChavesCitadas().Any(mantidas.Contains));
    }

    private static bool TemFaseConcluida(RegraDeComprovacaoNoDocumento regra, ExigenciasDeclaradas exigencias, AndamentoDasFases andamento) =>
        exigencias.DocumentosExigidos.Where(documento => regra.ChavesCitadas().Contains(documento.Chave.Valor, StringComparer.Ordinal))
            .Any(documento => andamento.FaseConcluida(documento.ExigidoNaFaseId));

    private static FieldError Recusa(string ponto, string codigo) => new(ponto, new DomainError(codigo,
        codigo == RetificacaoErrorCodes.FaseConcluidaAlterada
            ? "O grupo reúne exigências de fase concluída e não pode perder itens."
            : "A retificação só pode mudar as regras de comprovação no que a inclusão ou a retirada de exigências permite."));
}
