namespace Unifesspa.UniPlus.Selecao.Domain.Enums;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// Quem pode apresentar o recurso contra um ato, como o edital declara para cada recurso da fase ou da etapa. A opção não
/// é fixada por tipo de fase nem de processo: cada recurso escolhe a sua.
/// </summary>
public enum QuemPodeRecorrer
{
    [CodigoDeContrato(
        "TODOS_OS_PARTICIPANTES_DO_ATO",
        "Todos os que participaram do ato",
        Descricao = "Qualquer pessoa que participou do ato recorrido pode recorrer, como no gabarito preliminar.")]
    TodosOsParticipantesDoAto = 1,

    [CodigoDeContrato(
        "CADA_UM_CONTRA_O_PROPRIO_RESULTADO",
        "Cada candidato, contra o próprio resultado",
        Descricao = "Cada candidato só pode recorrer do resultado que lhe diz respeito, como nas notas e na classificação.")]
    CadaUmContraOProprioResultado = 2,

    [CodigoDeContrato(
        "SO_QUEM_TEVE_RESULTADO_DESFAVORAVEL",
        "Só quem teve resultado desfavorável",
        Descricao = "Só pode recorrer quem teve resultado desfavorável no ato, como na análise de banca e na homologação das inscrições.")]
    SoQuemTeveResultadoDesfavoravel = 3,
}
