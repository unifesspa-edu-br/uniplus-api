namespace Unifesspa.UniPlus.Selecao.Contracts;

/// <summary>Uma pessoa com vaga no resultado definitivo publicado. Não traz nome nem CPF.</summary>
/// <param name="InscricaoId">A inscrição da pessoa.</param>
/// <param name="OfertaCursoId">O curso em que ela tem a vaga.</param>
/// <param name="ModalidadeUtilizada">A modalidade pela qual a pessoa ocupou a vaga.</param>
/// <param name="ModalidadeDaVaga">A modalidade da vaga no quadro; difere da utilizada quando a vaga foi remanejada.</param>
/// <param name="OrdemDoPreenchimento">A ordem em que a vaga foi preenchida no curso, a partir de 1.</param>
/// <param name="Desempenho">O resultado da pessoa na classificação do curso.</param>
public sealed record ClassificadoParaAVaga(
    Guid InscricaoId,
    Guid OfertaCursoId,
    string ModalidadeUtilizada,
    string ModalidadeDaVaga,
    int OrdemDoPreenchimento,
    DesempenhoDoClassificado Desempenho)
{
    // A modalidade da pessoa não pode chegar a log pela representação em texto do registro.
    public override string ToString() => nameof(ClassificadoParaAVaga);
}
