namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.Votacao;

/// <summary>O que o voto já registrado em um lugar diz sobre um novo voto por ele.</summary>
internal enum ConflitoNoLugar
{
    /// <summary>O lugar está livre, ou o voto é da mesma pessoa em outro sentido.</summary>
    Nenhum,

    OutraPessoaJaVotou,

    /// <summary>A mesma pessoa já votou por este lugar no sentido informado.</summary>
    MesmoSentidoDoAnterior,
}
