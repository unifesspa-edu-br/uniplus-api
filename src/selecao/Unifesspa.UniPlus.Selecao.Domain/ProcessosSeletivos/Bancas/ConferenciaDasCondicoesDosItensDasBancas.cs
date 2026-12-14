namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Confere a disponibilidade dos dados das condições no ponto em que a banca atua.</summary>
public static class ConferenciaDasCondicoesDosItensDasBancas
{
    public static IReadOnlyList<FieldError> Conferir(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, IReadOnlySet<string> dadosDoCatalogo)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(conhecimento);
        ArgumentNullException.ThrowIfNull(dadosDoCatalogo);
        return [.. DasFases(configuracao, conhecimento, dadosDoCatalogo), .. DasEtapas(configuracao, conhecimento, dadosDoCatalogo)];
    }

    private static IEnumerable<FieldError> DasFases(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo) =>
        configuracao.Cronograma.CronogramaFases.SelectMany((fase, indice) => fase.BancasRequeridas.SelectMany((banca, posicao) =>
            DaBanca(configuracao.Cronograma.ConferenciasDasBancas.Buscar(banca.Chave), new(fase, null), $"fases[{indice}].bancasRequeridas[{posicao}]", conhecimento, catalogo)));

    private static IEnumerable<FieldError> DasEtapas(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo) =>
        configuracao.Avaliacao.Etapas.SelectMany((etapa, indice) => DaEtapa(configuracao, etapa, indice, conhecimento, catalogo));

    private static IEnumerable<FieldError> DaEtapa(ConfiguracaoDeclarada configuracao, EtapaProcesso etapa, int indice, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo)
    {
        bool preAnalise = etapa.FaseProdutoraChave is not null || etapa.EtapaProdutoraChave is not null
            || configuracao.Avaliacao.Etapas.Any(e => string.Equals(e.EtapaDePreAnaliseChave, etapa.Chave.Valor, StringComparison.Ordinal));
        IEnumerable<PontoDeUso> pontos = preAnalise ? PontosDaPreAnalise(configuracao, etapa) : PontoDaEtapa(configuracao, etapa);
        return etapa.Bancas.SelectMany((banca, posicao) => pontos.SelectMany(ponto => DaBanca(
            configuracao.Avaliacao.ConferenciasDasBancas.Buscar(banca.Chave), ponto, $"etapas[{indice}].bancas[{posicao}]", conhecimento, catalogo)));
    }

    private static IEnumerable<PontoDeUso> PontoDaEtapa(ConfiguracaoDeclarada configuracao, EtapaProcesso etapa) =>
        configuracao.Cronograma.CronogramaFases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .Select(static fase => new PontoDeUso(fase, null));

    private static IEnumerable<PontoDeUso> PontosDaPreAnalise(ConfiguracaoDeclarada configuracao, EtapaProcesso etapa)
    {
        if (etapa.FaseProdutoraChave is not null && etapa.EtapaProdutoraChave is not null) return [];
        if (etapa.EtapaProdutoraChave is { } chave && !configuracao.Avaliacao.Etapas.Any(e => string.Equals(e.Chave.Valor, chave, StringComparison.Ordinal))) return [];
        FaseCronograma? produtora = configuracao.Cronograma.CronogramaFases
            .FirstOrDefault(fase => string.Equals(fase.Chave.Valor, etapa.FaseProdutoraChave, StringComparison.Ordinal));
        return configuracao.Coleta.Formularios.Where(formulario =>
            (produtora is not null && formulario.FaseId == produtora.Id)
            || (etapa.EtapaProdutoraChave is not null && string.Equals(formulario.EtapaProdutoraChave, etapa.EtapaProdutoraChave, StringComparison.Ordinal)))
            .SelectMany(formulario => configuracao.Cronograma.CronogramaFases.Where(fase => fase.Id == formulario.FaseId)
                .Select(fase => new PontoDeUso(fase, formulario.Declarado)));
    }

    private static IEnumerable<FieldError> DaBanca(ConferenciaDaBancaDeclarada? banca, PontoDeUso ponto, string campo, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo) =>
        banca?.Itens.SelectMany((item, indice) => item.Condicoes.OrderBy(static c => c.Alternativa).ThenBy(static c => c.Posicao)
            .Select(condicao => DaCondicao(condicao, ponto, $"{campo}.itensDeConferencia[{indice}].condicoes[{condicao.Alternativa - 1}][{condicao.Posicao - 1}].codigoDoDado", conhecimento, catalogo))
            .OfType<FieldError>()) ?? [];

    private static FieldError? DaCondicao(CondicaoDoItemDaBanca condicao, PontoDeUso ponto, string campo, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo)
    {
        string dado = condicao.CodigoDoDado;
        if (!catalogo.Contains(dado)) return null;
        ConhecimentoNaExigencia resultado = conhecimento.NaExigencia(dado, ponto);
        if (resultado.Situacao == ConhecimentoDoDadoNoPonto.ForaDoProcesso) return null;
        DomainError? recusa = resultado.Recusa;
        if (recusa?.Code == DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado)
            recusa = new DomainError(recusa.Code, "O dado citado não é conhecido quando a banca atua.");
        return recusa is null ? null : new FieldError(campo, recusa, Origem: dado);
    }
}
