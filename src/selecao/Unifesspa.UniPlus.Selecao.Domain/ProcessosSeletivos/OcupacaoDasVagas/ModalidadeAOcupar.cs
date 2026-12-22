namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>Uma modalidade da oferta com as vagas a ocupar e as modalidades que recebem as que ficarem sem candidato, na ordem do quadro.</summary>
internal sealed record ModalidadeAOcupar(string Codigo, int Quantidade, IReadOnlyList<string> Destinos);
