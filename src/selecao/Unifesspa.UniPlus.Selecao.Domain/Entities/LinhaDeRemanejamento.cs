namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

public sealed class LinhaDeRemanejamento : EntityBase
{
    private readonly List<DestinoDaVagaRemanejada> _destinos = [];
    public Guid PreenchimentoDasVagasId { get; private set; }
    public int Posicao { get; private set; }
    public string ModalidadeCodigo { get; private set; } = string.Empty;
    public IReadOnlyList<DestinoDaVagaRemanejada> Destinos => _destinos.OrderBy(destino => destino.Ordem).ToList().AsReadOnly();

    private LinhaDeRemanejamento() { }

    internal LinhaDeRemanejamento(Guid preenchimentoId, int posicao, string codigo, IReadOnlyList<string?>? destinos)
    {
        PreenchimentoDasVagasId = preenchimentoId;
        Posicao = posicao;
        ModalidadeCodigo = codigo;
        if (destinos is not null)
        {
            for (int indice = 0; indice < destinos.Count; indice++)
            {
                _destinos.Add(new DestinoDaVagaRemanejada(Id, indice + 1, destinos[indice]!));
            }
        }
    }
}
