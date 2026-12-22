namespace Unifesspa.UniPlus.Selecao.Contracts;

using Unifesspa.UniPlus.Kernel.Domain.OfertasDeCurso;

/// <summary>Uma oferta de curso do processo, com as modalidades que ela declara, tenham ou não vaga.</summary>
/// <param name="OfertaCursoId">A oferta, como a inscrição a cita.</param>
/// <param name="Oferta">A cópia dos dados da oferta congelada na versão.</param>
/// <param name="Modalidades">As modalidades declaradas na oferta.</param>
public sealed record OfertaNaVersaoVigente(
    Guid OfertaCursoId, CopiaDaOfertaDeCurso Oferta, IReadOnlyList<ModalidadeNaOferta> Modalidades);
