namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal static class ProtecaoDasExigencias
{
    internal static PlanoDaProtecaoVigente Planejar(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias protecao)
    {
        ArgumentNullException.ThrowIfNull(configuracao);
        ArgumentNullException.ThrowIfNull(protecao);

        return new PlanoDaProtecaoVigente([.. configuracao.Exigencias.DocumentosExigidos
            .Where(exigencia => protecao.PorExigencia.ContainsKey(exigencia.Id))
            .Select(exigencia => (exigencia, protecao.PorExigencia[exigencia.Id]))]);
    }

    internal static ClassificacaoDeProtecao ClassificacaoEfetiva(DocumentoExigido exigencia, ProtecaoVigenteDasExigencias? protecao) =>
        protecao is not null && protecao.PorExigencia.TryGetValue(exigencia.Id, out ProtecaoDoDocumento? efetiva)
            ? efetiva.Classificacao
            : exigencia.ClassificacaoProtecao;

    private static IEnumerable<(DocumentoExigido Exigencia, int Posicao)> ComProtecaoDecidida(
        ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        configuracao.Exigencias.DocumentosExigidos.Select(static (exigencia, posicao) => (Exigencia: exigencia, Posicao: posicao))
            .Where(item => protecao is null || !protecao.ExigenciasRecusadasPelaAprovacao.Contains(item.Exigencia.Id));

    internal static IReadOnlyList<FieldError> RecusasDoDadoComprovadoForaDoProcesso(
        ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        [.. ComprovadosSemColetaNemCalculo(configuracao, protecao)
            .Where(dado => !configuracao.Origem.DadoEnviadoSemAdocao(dado.Codigo)).Select(RecusaDoDadoForaDoProcesso)];

    /// <summary>Se alguma exigência comprova dado que só está em parte do documento que a leitura não adotou: o dado não foi conferido.</summary>
    internal static bool AlgumaComprovaDadoNaoLido(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        ComprovadosSemColetaNemCalculo(configuracao, protecao).Any(dado => configuracao.Origem.DadoEnviadoSemAdocao(dado.Codigo));

    private static IEnumerable<DadoComprovado> ComprovadosSemColetaNemCalculo(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        protecao is null ? [] : ComProtecaoDecidida(configuracao, protecao)
            .SelectMany(static item => item.Exigencia.DadosComprovados.Select((codigo, indice) => new DadoComprovado(item.Exigencia, item.Posicao, codigo, indice)))
            .Where(dado => !protecao.ClassificacaoDosDadosDerivados.ContainsKey(dado.Codigo)
                && !protecao.DerivadosSemProtecaoAprovada.Contains(dado.Codigo)
                && !configuracao.Coleta.Campos.Any(campo => string.Equals(campo.DadoCodigo, dado.Codigo, StringComparison.Ordinal)));

    private static FieldError RecusaDoDadoForaDoProcesso(DadoComprovado dado) =>
        new(CaminhosDasExigencias.DoDadoComprovado(dado.PosicaoDaExigencia, dado.Indice),
            new DomainError(DocumentoExigido.DadoComprovadoForaDoProcesso,
                $"A exigência do documento {TextoCodigoENome.Descrever(dado.Exigencia.TipoDocumentoCodigo, dado.Exigencia.TipoDocumentoNome)} comprova um dado que o processo não coleta nem calcula. Inclua o dado num formulário, cadastre o cálculo dele ou retire-o dos dados comprovados da exigência."), dado.Codigo);

    private sealed record DadoComprovado(DocumentoExigido Exigencia, int PosicaoDaExigencia, string Codigo, int Indice);

    internal static IReadOnlyList<FieldError> RecusasDaProtecaoDasExigencias(
        ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        [.. ComProtecaoDecidida(configuracao, protecao)
            .Select(item => MenosProtegidaQueODado(item.Exigencia, item.Posicao, DadoMaisProtegido(configuracao, protecao, item.Exigencia), protecao))
            .OfType<FieldError>()];

    private static (string Codigo, ClassificacaoDeProtecao Nivel)? DadoMaisProtegido(
        ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao, DocumentoExigido exigencia)
    {
        (string Codigo, ClassificacaoDeProtecao Nivel)? maisProtegido = null;
        foreach (string codigo in exigencia.DadosComprovados.Order(StringComparer.Ordinal))
        {
            if (NivelDoDado(configuracao.Coleta.Campos, protecao?.ClassificacaoDosDadosDerivados, codigo) is { } nivel && (maisProtegido is not { } atual || nivel > atual.Nivel))
            {
                maisProtegido = (codigo, nivel);
            }
        }

        return maisProtegido;
    }

    /// <summary>O nível que o processo congelou para o dado: o da coleta, ou o do dado derivado; nulo sem nenhum dos dois.</summary>
    internal static ClassificacaoDeProtecao? NivelDoDado(
        IReadOnlyList<DadoColetado> campos, IReadOnlyDictionary<string, ClassificacaoDeProtecao>? derivados, string codigo)
    {
        ClassificacaoDeProtecao[] daColeta =
        [
            .. campos.Where(f => string.Equals(f.DadoCodigo, codigo, StringComparison.Ordinal))
                .Select(static f => ClassificacoesDeProtecao.Analisar(f.ClassificacaoProtecao)),
        ];

        return daColeta.Length > 0 ? daColeta.Max()
            : derivados?.TryGetValue(codigo, out ClassificacaoDeProtecao doDerivado) == true ? doDerivado
            : null;
    }

    private static FieldError? MenosProtegidaQueODado(
        DocumentoExigido exigencia, int posicao, (string Codigo, ClassificacaoDeProtecao Nivel)? maisProtegido, ProtecaoVigenteDasExigencias? protecao)
    {
        ClassificacaoDeProtecao classificacao = ClassificacaoEfetiva(exigencia, protecao);
        return maisProtegido is { } decisivo && classificacao < decisivo.Nivel
            ? new FieldError(CaminhosDasExigencias.DaExigencia(posicao), new DomainError(
                ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado,
                $"A exigência do tipo de documento {TextoCodigoENome.Descrever(exigencia.TipoDocumentoCodigo, exigencia.TipoDocumentoNome)} é {ClassificacoesDeProtecao.ParaTokenCanonico(classificacao)} "
                + $"e comprova o dado '{decisivo.Codigo}', que é {ClassificacoesDeProtecao.ParaTokenCanonico(decisivo.Nivel)}. "
                + "Exija um tipo de documento com ao menos essa proteção ou retire o dado da exigência."), decisivo.Codigo)
            : null;
    }
}
