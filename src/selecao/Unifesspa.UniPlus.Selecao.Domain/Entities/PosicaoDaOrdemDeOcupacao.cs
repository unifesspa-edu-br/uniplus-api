namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;

public sealed class PosicaoDaOrdemDeOcupacao : EntityBase
{
    public Guid PreenchimentoDasVagasId { get; private set; }
    public int Posicao { get; private set; }
    public string ModalidadeCodigo { get; private set; } = string.Empty;

    private PosicaoDaOrdemDeOcupacao() { }

    internal PosicaoDaOrdemDeOcupacao(Guid preenchimentoId, int posicao, string codigo)
    {
        PreenchimentoDasVagasId = preenchimentoId;
        Posicao = posicao;
        ModalidadeCodigo = codigo;
    }
}
