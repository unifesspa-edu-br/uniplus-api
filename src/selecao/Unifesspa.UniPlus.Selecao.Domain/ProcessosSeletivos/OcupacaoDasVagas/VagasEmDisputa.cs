namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.OcupacaoDasVagas;

/// <summary>As vagas que não bastam para todas as pessoas empatadas sem critério que as separe.</summary>
/// <param name="ModalidadeUtilizada">A modalidade pela qual as pessoas concorrem a essas vagas; difere da modalidade da vaga quando ela foi remanejada.</param>
/// <param name="Vagas">Quantas vagas restam, sempre menos do que as pessoas em disputa.</param>
public sealed record VagasEmDisputa(string ModalidadeDaVaga, string ModalidadeUtilizada, int Vagas, IReadOnlyList<Guid> Inscricoes);
