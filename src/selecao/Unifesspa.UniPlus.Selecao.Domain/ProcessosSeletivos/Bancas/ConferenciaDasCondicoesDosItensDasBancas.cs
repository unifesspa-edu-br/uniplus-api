namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Conferencia;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Referencias;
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

    /// <summary>Se alguma condição de banca ou de público de etapa cita dado que só está em parte do documento que a leitura não adotou.</summary>
    internal static bool AlgumaCitaDadoNaoLido(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento) =>
        ReferenciasVivas.CondicoesDasBancas(configuracao).Select(static condicao => condicao.Dado)
            .Concat(configuracao.Avaliacao.Etapas.SelectMany(static etapa => etapa.CondicaoDoPublico?.NasPosicoes ?? []).Select(static posicao => posicao.Condicao.Dado))
            .Any(conhecimento.DependeDeDadoNaoLido);

    private static IEnumerable<FieldError> DasFases(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo) =>
        configuracao.Cronograma.CronogramaFases.SelectMany((fase, indice) => fase.BancasRequeridas.SelectMany((banca, posicao) =>
            DaBanca(configuracao.Cronograma.ConferenciasDasBancas.Buscar(banca.Chave), new(fase, null), $"fases[{indice}].bancasRequeridas[{posicao}]", conhecimento, catalogo, configuracao, null)));

    private static IEnumerable<FieldError> DasEtapas(ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo) =>
        configuracao.Avaliacao.Etapas.SelectMany((etapa, indice) => DaEtapa(configuracao, etapa, indice, conhecimento, catalogo));

    private static IEnumerable<FieldError> DaEtapa(ConfiguracaoDeclarada configuracao, EtapaProcesso etapa, int indice, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo)
    {
        bool preAnalise = etapa.Vinculos.TemProdutora
            || DestinosDoProcesso.IndicadaParaPreAnalisePorQualquerEtapa(etapa.Chave.Valor, configuracao.Avaliacao.Etapas);
        IEnumerable<PontoDeUso> pontos = preAnalise ? PontosDaPreAnalise(configuracao, etapa) : PontoDaEtapa(configuracao, etapa);
        return [.. etapa.Bancas.SelectMany((banca, posicao) => pontos.SelectMany(ponto => DaBanca(
            configuracao.Avaliacao.ConferenciasDasBancas.Buscar(banca.Chave), ponto, $"etapas[{indice}].bancas[{posicao}]", conhecimento, catalogo, configuracao, etapa))),
            .. (etapa.CondicaoDoPublico?.NasPosicoes ?? []).SelectMany(posicao => pontos
                .Select(ponto => DoDado(posicao.Condicao.Dado, ponto, $"etapas[{indice}].condicaoDoPublico[{posicao.Clausula}][{posicao.Posicao}].codigoDoDado", conhecimento, catalogo, configuracao, etapa))
                .OfType<FieldError>()).Distinct()];
    }

    private static IEnumerable<PontoDeUso> PontoDaEtapa(ConfiguracaoDeclarada configuracao, EtapaProcesso etapa) =>
        configuracao.Cronograma.CronogramaFases.Where(fase => string.Equals(fase.Codigo, etapa.FaseCodigo, StringComparison.Ordinal))
            .Select(static fase => new PontoDeUso(fase, null));

    private static IEnumerable<PontoDeUso> PontosDaPreAnalise(ConfiguracaoDeclarada configuracao, EtapaProcesso etapa)
    {
        if (etapa.Vinculos.RecusaDeProdutorasSimultaneas() is not null) return [];
        if (etapa.EtapaProdutoraChave is { } chave && !configuracao.Avaliacao.Etapas.Any(e => string.Equals(e.Chave.Valor, chave, StringComparison.Ordinal))) return [];
        return FormulariosDaProdutora.De(etapa.Vinculos, configuracao.Coleta, configuracao.Cronograma)
            .Select(static par => new PontoDeUso(par.Fase, par.Formulario.Declarado));
    }

    private static IEnumerable<FieldError> DaBanca(ConferenciaDaBancaDeclarada? banca, PontoDeUso ponto, string campo, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo, ConfiguracaoDeclarada configuracao, EtapaProcesso? etapa) =>
        banca?.Itens.SelectMany((item, indice) => item.Condicoes
            .Select(condicao => DaCondicao(condicao, ponto, $"{campo}.itensDeConferencia[{indice}].condicoes[{condicao.Alternativa - 1}][{condicao.Posicao - 1}].codigoDoDado", conhecimento, catalogo, configuracao, etapa))
            .OfType<FieldError>()) ?? [];

    private static FieldError? DaCondicao(ComparacaoDoItemDeConferencia condicao, PontoDeUso ponto, string campo, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo, ConfiguracaoDeclarada configuracao, EtapaProcesso? etapa)
        => DoDado(condicao.CodigoDoDado, ponto, campo, conhecimento, catalogo, configuracao, etapa);

    private static FieldError? DoDado(string dado, PontoDeUso ponto, string campo, ConhecimentoDosDados conhecimento, IReadOnlySet<string> catalogo, ConfiguracaoDeclarada configuracao, EtapaProcesso? etapa)
    {
        if (!catalogo.Contains(dado)) return null;
        DomainError? recusaDaFase = conhecimento.RecusaDaFaseNaExigencia(dado, ponto);
        if (recusaDaFase is not null) return new FieldError(campo, recusaDaFase, Origem: dado);
        DomainError? recusaDaEtapa = RecusaDaEtapa(dado, ponto, etapa, configuracao, conhecimento);
        if (recusaDaEtapa is not null) return new FieldError(campo, recusaDaEtapa, Origem: dado);
        ConhecimentoNaExigencia resultado = conhecimento.NaExigencia(dado, ponto);
        DomainError? recusa = resultado.Recusa;
        if (recusa?.Code == DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado)
            recusa = new DomainError(recusa.Code, "O dado citado não é conhecido quando a banca atua.");
        return recusa is null ? null : new FieldError(campo, recusa, Origem: dado);
    }
    private static DomainError? RecusaDaEtapa(string dado, PontoDeUso ponto, EtapaProcesso? etapa, ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento)
    {
        if (etapa is null || !string.Equals(etapa.FaseCodigo, ponto.Fase.Codigo, StringComparison.Ordinal)) return null;
        return IndisponivelNaEtapa(dado, ponto, etapa, configuracao, conhecimento, [])
            ? new DomainError(DocumentoExigidoErrorCodes.DadoDeFormularioNaoAlcancado, "O dado citado ainda não está disponível quando a banca atua.") : null;
    }

    private static bool IndisponivelNaEtapa(string dado, PontoDeUso ponto, EtapaProcesso etapa, ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento, HashSet<string> visitados)
    {
        if (!visitados.Add(dado)) return false;
        return ProdutoraPosterior(dado, ponto, etapa, configuracao, conhecimento)
            || (conhecimento.Catalogo.DependenciasDosDerivados.GetValueOrDefault(dado) ?? [])
                .Any(dependencia => IndisponivelNaEtapa(dependencia, ponto, etapa, configuracao, conhecimento, visitados));
    }

    private static bool ProdutoraPosterior(string dado, PontoDeUso ponto, EtapaProcesso etapa, ConfiguracaoDeclarada configuracao, ConhecimentoDosDados conhecimento)
    {
        ColetaDoFormulario[] produtores = conhecimento.Coletas.Where(coleta => coleta.Produz(dado)
            && AlcanceDasRespostas.Alcanca(ponto, coleta.Formulario, conhecimento.Cronograma)).ToArray();
        return produtores.Length > 0 && produtores.All(coleta => !DoFormularioDaPreAnalise(coleta, ponto, etapa, configuracao)
            && configuracao.Coleta.Formularios.Any(formulario =>
            formulario.Codigo == coleta.Formulario.Codigo && formulario.FaseId == ponto.Fase.Id
            && configuracao.Avaliacao.Etapas.Any(produtora => produtora.Chave.Valor == formulario.EtapaProdutoraChave
                && produtora.FaseCodigo == etapa.FaseCodigo && produtora.Ordem >= etapa.Ordem)));
    }

    private static bool DoFormularioDaPreAnalise(ColetaDoFormulario coleta, PontoDeUso ponto, EtapaProcesso etapa, ConfiguracaoDeclarada configuracao) =>
        etapa.Carater == CaraterEtapa.Conferencia && ponto.Formulario is not null
        && coleta.Formulario.Codigo == ponto.Formulario.Codigo && coleta.Formulario.FaseId == ponto.Formulario.FaseId
        && DestinosDoProcesso.IndicadaParaPreAnalise(etapa.Chave.Valor, configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas);
}
