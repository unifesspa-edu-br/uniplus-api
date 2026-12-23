namespace Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;

/// <summary>
/// O comprovante de um envio de formulário para uma convocação, pronto para exibir: o texto é o da versão do edital fixada na
/// chamada, e os valores são os que aquele envio gravou. Só o dono da inscrição o recebe.
/// </summary>
public sealed record ComprovanteDaConvocacaoDto
{
    /// <summary>O titular da inscrição.</summary>
    public required CandidatoDoComprovanteDto Candidato { get; init; }

    /// <summary>A inscrição e o envio.</summary>
    public required InscricaoNoComprovanteDaConvocacaoDto Inscricao { get; init; }

    /// <summary>Os dados do processo seletivo.</summary>
    public required ProcessoNoComprovanteDto Processo { get; init; }

    /// <summary>A convocação para a qual o formulário foi enviado.</summary>
    public required ConvocacaoNoComprovanteDto Convocacao { get; init; }

    /// <summary>Os dados do formulário enviado.</summary>
    public required FormularioNoComprovanteDto Formulario { get; init; }
}

/// <summary>A inscrição e o envio no comprovante da convocação, com a posição dele entre os envios do mesmo formulário nela.</summary>
public sealed record InscricaoNoComprovanteDaConvocacaoDto
{
    /// <summary>A inscrição a que o comprovante pertence.</summary>
    public required Guid InscricaoId { get; init; }

    /// <summary>A posição do comprovante na ordem de emissão do formulário na convocação, a partir de 1.</summary>
    public required int Numero { get; init; }

    /// <summary>Quantos comprovantes o formulário emitiu na convocação.</summary>
    public required int Total { get; init; }

    /// <summary>Se é o último emitido, o que vale; os anteriores foram substituídos por um envio posterior.</summary>
    public required bool Vale { get; init; }

    /// <summary>O número do comprovante anterior; nulo no primeiro.</summary>
    public int? NumeroAnterior { get; init; }

    /// <summary>O número do comprovante seguinte; nulo no último.</summary>
    public int? NumeroSeguinte { get; init; }

    /// <summary>O envio que o comprovante registra.</summary>
    public required EnvioDoComprovanteDto Envio { get; init; }
}

/// <summary>A convocação no comprovante.</summary>
/// <param name="ConvocacaoId">A convocação.</param>
/// <param name="FaseChave">A fase do processo que convocou.</param>
/// <param name="OfertaCursoId">A oferta de curso pela qual a pessoa foi convocada.</param>
/// <param name="NomeDoCurso">O curso da oferta, como a versão fixada na chamada o nomeia.</param>
/// <param name="ModalidadeCodigo">O código da modalidade em que a pessoa foi convocada.</param>
/// <param name="ModalidadeNome">O nome da modalidade, como a chamada o publicou.</param>
public sealed record ConvocacaoNoComprovanteDto(
    Guid ConvocacaoId, string FaseChave, Guid OfertaCursoId, string NomeDoCurso, string ModalidadeCodigo, string ModalidadeNome);
