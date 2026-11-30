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

    /// <summary>As exigências que a conferência da aprovação não recusou: só nelas a proteção está decidida para as pendências lerem.</summary>
    private static IEnumerable<DocumentoExigido> ComProtecaoDecidida(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        protecao is null
            ? configuracao.Exigencias.DocumentosExigidos
            : configuracao.Exigencias.DocumentosExigidos.Where(exigencia => !protecao.ExigenciasRecusadasPelaAprovacao.Contains(exigencia.Id));

    /// <summary>
    /// Cada dado que uma exigência diz comprovar é coletado por algum formulário do processo ou é dado
    /// derivado congelado na publicação: só assim tem classificação congelada com que comparar.
    /// </summary>
    internal static DomainError? PendenciaDoDadoComprovadoForaDoProcesso(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        protecao is null
            ? null
            : ComProtecaoDecidida(configuracao, protecao)
                .SelectMany(exigencia => DadosForaDoProcesso(configuracao, protecao, exigencia).Select(codigo => ForaDoProcesso(exigencia, codigo)))
                .FirstOrDefault();

    private static IEnumerable<string> DadosForaDoProcesso(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias protecao, DocumentoExigido exigencia) =>
        exigencia.DadosComprovados.Order(StringComparer.Ordinal).Where(codigo =>
            !protecao.ClassificacaoDosDadosDerivados.ContainsKey(codigo)
            && !protecao.DerivadosSemProtecaoAprovada.Contains(codigo)
            && !configuracao.Coleta.Campos.Any(f => string.Equals(f.DadoCodigo, codigo, StringComparison.Ordinal)));

    private static DomainError ForaDoProcesso(DocumentoExigido exigencia, string codigo) => new(
        DocumentoExigido.DadoComprovadoForaDoProcesso,
        $"A exigência do tipo de documento '{exigencia.TipoDocumentoCodigo}' comprova o dado '{codigo}', que o processo não coleta e que não é dado derivado do catálogo.");

    /// <summary>
    /// O tipo de documento congelado na exigência é tão protegido quanto o mais protegido dos dados
    /// que ela comprova, na classificação que cada dado tem congelada no processo: um laudo
    /// classificado como pessoal não comprova um dado sensível, porque o arquivo do laudo carrega
    /// o dado do dado. O dado que só aciona a exigência pelo gatilho não entra na conferência, e a
    /// exigência sem dado comprovado vale pela classificação do tipo. O dado que o processo não
    /// coleta é outra pendência (<see cref="PendenciaDoDadoComprovadoForaDoProcesso"/>) e não conta aqui.
    /// </summary>
    internal static DomainError? PendenciaDaProtecaoDasExigencias(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao) =>
        ComProtecaoDecidida(configuracao, protecao)
            .Where(static e => e.DadosComprovados.Length > 0)
            .Select(exigencia => MenosProtegidaQueODado(exigencia, DadoMaisProtegido(configuracao, protecao, exigencia), protecao))
            .FirstOrDefault(static pendencia => pendencia is not null);

    private static (string Codigo, ClassificacaoDeProtecao Nivel)? DadoMaisProtegido(
        ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao, DocumentoExigido exigencia)
    {
        (string Codigo, ClassificacaoDeProtecao Nivel)? maisProtegido = null;
        foreach (string codigo in exigencia.DadosComprovados.Order(StringComparer.Ordinal))
        {
            if (NivelDoDado(configuracao, protecao, codigo) is { } nivel && (maisProtegido is not { } atual || nivel > atual.Nivel))
            {
                maisProtegido = (codigo, nivel);
            }
        }

        return maisProtegido;
    }

    // O nível que o processo congelou para o dado: o da coleta, ou o do dado derivado; sem nenhum dos dois, o dado não conta.
    private static ClassificacaoDeProtecao? NivelDoDado(ConfiguracaoDeclarada configuracao, ProtecaoVigenteDasExigencias? protecao, string codigo)
    {
        ClassificacaoDeProtecao[] daColeta =
        [
            .. configuracao.Coleta.Campos.Where(f => string.Equals(f.DadoCodigo, codigo, StringComparison.Ordinal))
                .Select(static f => ClassificacoesDeProtecao.Analisar(f.ClassificacaoProtecao)),
        ];

        return daColeta.Length > 0 ? daColeta.Max()
            : protecao?.ClassificacaoDosDadosDerivados.TryGetValue(codigo, out ClassificacaoDeProtecao doDerivado) == true ? doDerivado
            : null;
    }

    private static DomainError? MenosProtegidaQueODado(
        DocumentoExigido exigencia, (string Codigo, ClassificacaoDeProtecao Nivel)? maisProtegido, ProtecaoVigenteDasExigencias? protecao)
    {
        ClassificacaoDeProtecao doTipo = ClassificacaoEfetiva(exigencia, protecao);

        return maisProtegido is { } decisivo && doTipo < decisivo.Nivel
            ? new DomainError(
                ProcessoSeletivoErrorCodes.ExigenciaMenosProtegidaQueDadoComprovado,
                $"A exigência do tipo de documento '{exigencia.TipoDocumentoCodigo}' ({exigencia.TipoDocumentoNome}) é {ClassificacoesDeProtecao.ParaTokenCanonico(doTipo)} "
                + $"e comprova o dado '{decisivo.Codigo}', que é {ClassificacoesDeProtecao.ParaTokenCanonico(decisivo.Nivel)}. "
                + "Exija um tipo de documento com ao menos essa proteção ou retire o dado da exigência.")
            : null;
    }
}
