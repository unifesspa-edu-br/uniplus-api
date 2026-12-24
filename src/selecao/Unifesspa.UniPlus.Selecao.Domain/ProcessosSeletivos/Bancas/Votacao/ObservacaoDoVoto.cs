namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

/// <summary>A observação que acompanha o voto: obrigatória, com o limite e os caracteres aceitos nos textos do parecer.</summary>
public sealed record ObservacaoDoVoto
{
    private ObservacaoDoVoto(TextoDoParecer texto)
    {
        Valor = texto.Valor;
        Recusas = texto.Informado ? texto.Recusas : [VotacaoDaBancaErrors.ObservacaoNaoInformada()];
    }

    /// <summary>O texto na forma em que é comparado e gravado.</summary>
    public string Valor { get; }

    /// <summary>O que impede gravar a observação; vazia quando ela serve.</summary>
    public IReadOnlyList<DomainError> Recusas { get; }

    public static ObservacaoDoVoto De(string? texto) => new(TextoDoParecer.DaExplicacao(texto));

    public override string ToString() => nameof(ObservacaoDoVoto);
}
