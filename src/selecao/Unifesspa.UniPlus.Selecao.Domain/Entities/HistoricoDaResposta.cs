namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Selecao.Domain.Enums;

public sealed record HistoricoDaResposta
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public Guid InscricaoId { get; init; }
    public Guid PreenchimentoId { get; init; }
    public Guid? OcorrenciaId { get; init; }
    public string? GrupoCodigo { get; init; }
    public string? MembroId { get; init; }
    public Guid? RecursoId { get; init; }
    public string FaseChave { get; init; } = null!;
    public AutoriaDoHistorico Autoria { get; init; }
    public string? Conta { get; init; }
    public DateTimeOffset RegistradoEm { get; init; }
    public string DadoCodigo { get; init; } = null!;
    public int? Posicao { get; init; }
    public OperacaoDoHistoricoDaResposta Operacao { get; init; }
    public OrigemDaResposta Origem { get; init; }
    public TipoDoValorDeResposta Tipo { get; init; }
    public string? ValorJson { get; init; }
    public byte[]? ValorCifrado { get; init; }

    // O texto que o record geraria traria o valor respondido.
    public override string ToString() => $"{nameof(HistoricoDaResposta)} {Id}";

    public void Conferir()
    {
        if (!Enum.IsDefined(Autoria) || (Autoria != AutoriaDoHistorico.Sistema && string.IsNullOrWhiteSpace(Conta)) || Conta?.Length > 255)
        {
            throw new InvalidOperationException("A autoria e a conta do histórico são inválidas.");
        }
        bool temUmValor = (ValorJson is null) != (ValorCifrado is null);
        bool semValor = ValorJson is null && ValorCifrado is null;
        if (Operacao == OperacaoDoHistoricoDaResposta.Gravado ? !temUmValor : Operacao != OperacaoDoHistoricoDaResposta.Removido || !semValor)
        {
            throw new InvalidOperationException("O valor não corresponde à operação do histórico.");
        }
    }
}
