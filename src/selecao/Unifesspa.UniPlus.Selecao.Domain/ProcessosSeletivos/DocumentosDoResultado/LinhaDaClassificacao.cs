namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Uma pessoa na classificação de um curso, no Anexo I.</summary>
/// <param name="Posicao">Nula para quem foi eliminado no curso, como a nota e a vaga.</param>
/// <param name="Eliminacao">Nula para quem não foi eliminado no curso.</param>
public sealed record LinhaDaClassificacao(
    IdentificacaoPublica Pessoa,
    int? Posicao,
    decimal? NotaFinal,
    VagaNoDocumento? Vaga,
    SituacaoNoDocumento Situacao,
    ExplicacaoDaEliminacao? Eliminacao)
{
    /// <summary>Sem nenhum dado da pessoa: a linha não pode sair em registro nem em mensagem.</summary>
    public override string ToString() => "Linha da classificação";
}
