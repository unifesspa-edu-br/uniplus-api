namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ClassificacaoDasInscricoes;

/// <summary>O que aconteceu com as vagas de uma modalidade da oferta. As vagas ofertadas são a soma das outras quatro quantidades.</summary>
/// <param name="Preenchidas">As vagas da modalidade que foram ocupadas, inclusive por quem concorre em outra.</param>
/// <param name="NaoCalculadas">As vagas que dependem de uma disputa ainda sem decisão, neste curso ou em outro.</param>
/// <param name="ModalidadeUtilizadaNaDisputa">A modalidade pela qual as pessoas empatadas concorrem às vagas em disputa; nula sem disputa.</param>
public sealed record VagasDaModalidadeNoCalculo(
    string Modalidade, int Ofertadas, int Preenchidas, int SemCandidato, int EmDisputa, int NaoCalculadas, string? ModalidadeUtilizadaNaDisputa);
