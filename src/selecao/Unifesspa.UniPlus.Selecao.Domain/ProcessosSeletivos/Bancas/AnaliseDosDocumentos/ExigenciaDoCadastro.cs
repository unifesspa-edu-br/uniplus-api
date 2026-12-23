namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>Uma exigência de documento como está no comprovante de envio da pessoa convocada.</summary>
/// <param name="ExigenciaId">A exigência de documento.</param>
/// <param name="OcorrenciaId">A referência da pessoa da família no formulário; nula quando a exigência é da própria pessoa candidata.</param>
/// <param name="EtapaId">A etapa que o edital declara para a exigência; nula quando ele não declara etapa.</param>
/// <param name="Obrigatoria">Se a exigência é obrigatória.</param>
/// <param name="Dispensada">Se a pessoa foi dispensada da exigência.</param>
/// <param name="TemArquivo">Se há arquivo para a exigência, inclusive o que ela aproveita de outra.</param>
public sealed record ExigenciaDoCadastro(Guid ExigenciaId, string? OcorrenciaId, Guid? EtapaId, bool Obrigatoria, bool Dispensada, bool TemArquivo)
{
    /// <summary>Precisa de decisão o documento apresentado, mesmo dispensado, e o obrigatório não dispensado, mesmo sem arquivo.</summary>
    internal bool PrecisaDeDecisao => TemArquivo || (Obrigatoria && !Dispensada);
}
