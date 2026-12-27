namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.DocumentosDoResultado;

/// <summary>Uma pessoa na lista de espera de uma modalidade de um curso, no Anexo II.</summary>
/// <param name="Modalidade">O código e o nome da modalidade.</param>
/// <param name="Colocacao">A colocação registrada no cálculo.</param>
public sealed record LinhaDaListaDeEspera(IdentificacaoPublica Pessoa, string Modalidade, int Colocacao)
{
    /// <summary>Sem nenhum dado da pessoa: a linha não pode sair em registro nem em mensagem.</summary>
    public override string ToString() => "Linha da lista de espera";
}
