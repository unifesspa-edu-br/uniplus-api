namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Coleta;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A obrigatoriedade dos formulários por fase (UNI-REQ-0144). O processo com inscrição pelo sistema tem ao
/// menos um formulário obrigatório na fase que coleta inscrição, e o de resultado importado não tem
/// formulário nela. Toda fase organizada em chamadas tem ao menos um formulário obrigatório: a recusa sai
/// uma por fase, na ordem do cronograma. O obrigatório numa fase do período de isenção só existe quando ela também coleta
/// inscrição, e nessa fase as duas recusas não se aplicam uma à outra: o obrigatório é o da inscrição e os
/// facultativos são os do pedido. O processo que cobra taxa tem ao menos um facultativo na janela, e o que
/// não cobra não tem nenhum. A primeira fase depois da importação sempre tem o obrigatório dos dados básicos
/// que a importação não traz; quais fatos ele coleta vem da importação declarada, e não de um fato fixo nesta regra; a habilitação sem exigência nem termo, nas demais, não precisa de formulário. As recusas
/// independentes saem juntas (ADR-0125).
/// </summary>
public static class ObrigatoriedadeDosFormularios
{
    private const string CampoDosFormularios = "formularios";

    public static IReadOnlyList<FieldError> Conferir(
        ProcessoDosFormularios processo, IReadOnlyList<ColetaDoFormulario> coletas, IReadOnlyCollection<FaseCronograma> cronograma, OrigemNoDocumento origem)
    {
        ArgumentNullException.ThrowIfNull(processo);
        ArgumentNullException.ThrowIfNull(coletas);
        ArgumentNullException.ThrowIfNull(cronograma);
        ArgumentNullException.ThrowIfNull(origem);

        FormularioDeclarado[] formularios = [.. coletas.Select(static coleta => coleta.Formulario)];
        HashSet<Guid> fasesDeInscricao = FasesQue(cronograma, static fase => fase.ColetaInscricao);
        return
        [
            .. RecusasDaInscricao(processo, formularios, fasesDeInscricao, origem),
            .. RecusasDaJanelaDeIsencao(processo, formularios, fasesDeInscricao, cronograma, origem),
            .. RecusasDasFasesOrganizadasEmChamadas(formularios, cronograma),
            .. RecusaDaPrimeiraFaseDepoisDaImportacao(processo, coletas, cronograma),
        ];
    }

    private static HashSet<Guid> FasesQue(IEnumerable<FaseCronograma> cronograma, Func<FaseCronograma, bool> criterio) =>
        [.. cronograma.Where(criterio).Select(static fase => fase.Id)];

    private static bool EstaEm(FormularioDeclarado formulario, HashSet<Guid> fases) => formulario.FaseId is { } faseId && fases.Contains(faseId);

    private static IEnumerable<FieldError> RecusasDaInscricao(
        ProcessoDosFormularios processo, IReadOnlyList<FormularioDeclarado> formularios, HashSet<Guid> fasesDeInscricao, OrigemNoDocumento origem)
    {
        if (!processo.InscricaoPeloSistema)
        {
            return Posicionados(formularios, origem).Where(formulario => EstaEm(formulario.Formulario, fasesDeInscricao)).Select(static formulario => Recusa(
                formulario,
                FormularioProcessoErrorCodes.InscricaoEmResultadoImportado,
                "O processo de resultado importado não tem formulário na fase que coleta inscrição."));
        }

        return formularios.Any(formulario => formulario.Obrigatorio && EstaEm(formulario, fasesDeInscricao))
            ? []
            : [new FieldError(CampoDosFormularios, new DomainError(
                FormularioProcessoErrorCodes.InscricaoSemFormularioObrigatorio,
                "O processo com inscrição pelo sistema precisa de ao menos um formulário obrigatório na fase que coleta inscrição."))];
    }

    private static IEnumerable<FieldError> RecusasDaJanelaDeIsencao(
        ProcessoDosFormularios processo, IReadOnlyList<FormularioDeclarado> formularios, HashSet<Guid> fasesDeInscricao,
        IReadOnlyCollection<FaseCronograma> cronograma, OrigemNoDocumento origem)
    {
        HashSet<Guid> fasesDaJanela = FasesQue(cronograma, static fase => fase.ColetaSolicitacaoIsencao);

        return
        [
            .. RecusasDoObrigatorioNaJanela(formularios, fasesDeInscricao, fasesDaJanela, origem),
            .. RecusasDoFacultativoNaJanela(
                processo, [.. Posicionados(formularios, origem).Where(formulario => !formulario.Formulario.Obrigatorio && EstaEm(formulario.Formulario, fasesDaJanela))]),
        ];
    }

    private static IEnumerable<FieldError> RecusasDoObrigatorioNaJanela(
        IReadOnlyList<FormularioDeclarado> formularios, HashSet<Guid> fasesDeInscricao, HashSet<Guid> fasesDaJanela, OrigemNoDocumento origem) =>
        Posicionados(formularios, origem)
            .Where(formulario => formulario.Formulario.Obrigatorio && EstaEm(formulario.Formulario, fasesDaJanela) && !EstaEm(formulario.Formulario, fasesDeInscricao))
            .Select(static formulario => Recusa(
                formulario,
                FormularioProcessoErrorCodes.FormularioDaIsencaoObrigatorio,
                "O formulário da fase de solicitação de isenção é facultativo: só a fase que também coleta inscrição tem formulário obrigatório."));

    private static IEnumerable<FieldError> RecusasDoFacultativoNaJanela(
        ProcessoDosFormularios processo, (FormularioDeclarado Formulario, int Posicao)[] facultativos)
    {
        if (!processo.CobraTaxa)
        {
            return facultativos.Select(static formulario => Recusa(
                formulario, FormularioProcessoErrorCodes.IsencaoSemTaxa, "O processo que não cobra taxa não tem formulário na fase de solicitação de isenção."));
        }

        return facultativos.Length > 0
            ? []
            : [new FieldError(CampoDosFormularios, new DomainError(
                FormularioProcessoErrorCodes.TaxaSemFormularioDeIsencao,
                "O processo que cobra taxa precisa de ao menos um formulário facultativo na fase de solicitação de isenção."))];
    }

    private static IEnumerable<FieldError> RecusasDasFasesOrganizadasEmChamadas(
        IReadOnlyList<FormularioDeclarado> formularios, IReadOnlyCollection<FaseCronograma> cronograma) =>
        cronograma
            .Select(static (fase, posicao) => (fase, posicao))
            .Where(par => par.fase.OrganizadaEmChamadas && !formularios.Any(formulario => formulario.Obrigatorio && formulario.FaseId == par.fase.Id))
            .OrderBy(static par => par.fase.Ordem)
            .Select(static par => new FieldError($"fases[{par.posicao}]", new DomainError(
                FormularioProcessoErrorCodes.ChamadasSemFormularioObrigatorio,
                MensagemDaFaseEmChamadasSemObrigatorio(par.fase))));

    private static string MensagemDaFaseEmChamadasSemObrigatorio(FaseCronograma fase) =>
        $"A{CitacaoDaFase.ComArtigo(fase.Citacao)[1..]} é organizada em chamadas e precisa de ao menos um formulário obrigatório. "
        + "Grave um formulário obrigatório ligado a essa fase e repita a operação; em processo já publicado, grave-o numa retificação.";

    private static IEnumerable<FieldError> RecusaDaPrimeiraFaseDepoisDaImportacao(
        ProcessoDosFormularios processo, IReadOnlyList<ColetaDoFormulario> coletas, IReadOnlyCollection<FaseCronograma> cronograma) =>
        processo.PrimeiraFaseDepoisDaImportacaoId is { } faseId
        && cronograma.Any(fase => fase.Id == faseId)
        && !coletas.Any(coleta => ObrigatorioNaFase(coleta, faseId))
            ? [new FieldError(CampoDosFormularios, new DomainError(
                FormularioProcessoErrorCodes.PosImportacaoSemFormularioObrigatorio,
                "A primeira fase depois da importação precisa de formulário obrigatório que coleta os dados que a importação não traz."))]
            : [];

    private static bool ObrigatorioNaFase(ColetaDoFormulario coleta, Guid faseId) =>
        coleta.Formulario.Obrigatorio && coleta.Formulario.FaseId == faseId;

    /// <summary>Cada formulário com a posição dele na lista das coletas, que é a canônica, na ordem em que veio no documento.</summary>
    private static IEnumerable<(FormularioDeclarado Formulario, int Posicao)> Posicionados(IReadOnlyList<FormularioDeclarado> formularios, OrigemNoDocumento origem) =>
        origem.NaOrdemDeOrigem(CampoDosFormularios, formularios.Count).Select(posicao => (formularios[posicao], posicao));

    private static FieldError Recusa((FormularioDeclarado Formulario, int Posicao) formulario, string codigo, string mensagem) =>
        new($"{CampoDosFormularios}[{formulario.Posicao}]", new DomainError(codigo, mensagem));
}
