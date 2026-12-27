namespace Unifesspa.UniPlus.Authorization.Abstractions;

using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>
/// Porta pela qual a decisão pergunta quem está designado a uma banca. Quem guarda as designações a implementa; o ponto
/// de decisão só pergunta, sem conhecer o armazenamento. Nenhuma resposta é guardada entre chamadas: a designação e a
/// revogação valem na chamada seguinte. O instante da pergunta é sempre informado por quem chama.
/// </summary>
public interface IDesignacaoDeBanca
{
    /// <summary>
    /// Se a pessoa tem designação vigente à banca <b>e</b> essa banca é a da fase, da etapa e do processo informados: a
    /// designação a outra banca, ou a uma banca que não é do lugar pedido, não vale. A porta é quem conhece o lugar de
    /// cada banca, então o vínculo é conferido aqui, e nunca presumido pelo chamador.
    /// </summary>
    /// <remarks>
    /// A substituição em curso, em qualquer função, retira o titular substituído e põe o substituto no lugar: os dois nunca
    /// atuam juntos, e o titular volta quando a substituição termina.
    /// O lugar da banca é conferido na versão publicada que <see cref="VinculosDaBanca.VersaoConfiguracaoId"/> aponta; sem
    /// ela, na configuração em edição do processo. A mesma regra vale para <see cref="ExercePresidenciaAsync"/> e
    /// <see cref="ConduzOTrabalhoDaBancaAsync"/>.
    /// </remarks>
    /// <param name="emissor">O emissor do token. O <c>contaId</c> só identifica a pessoa dentro do emissor que o expediu.</param>
    /// <param name="contaId">O <c>contaId</c> do token.</param>
    /// <param name="processoId">O processo seletivo a que o ato pertence.</param>
    /// <param name="banca">A banca e o lugar dela: a fase e, quando o ato é de uma etapa, a etapa.</param>
    /// <param name="instante">O instante em que a designação precisa estar vigente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task<bool> TemDesignacaoVigenteAsync(
        string emissor, string contaId, Guid processoId, VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>
    /// Se a pessoa integra a banca: tem designação vigente a ela em qualquer função, titular ou suplente, em exercício ou não. O
    /// suplente que não está substituindo e o titular substituído integram a banca. Serve só à consulta; praticar ato na banca usa
    /// <see cref="TemDesignacaoVigenteAsync"/>.
    /// </summary>
    Task<bool> IntegraABancaAsync(
        string emissor, string contaId, Guid processoId, VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>
    /// Se a pessoa exerce a presidência: o titular da presidência enquanto não está substituído e, durante a substituição em
    /// curso da presidência, a vice-presidência que a substitui. Quem está substituído não exerce.
    /// </summary>
    Task<bool> ExercePresidenciaAsync(
        string emissor, string contaId, Guid processoId, VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>
    /// Se a pessoa conduz o trabalho da banca: a presidência ou a vice-presidência titular enquanto não está substituída e, durante a
    /// substituição em curso de uma delas, quem a substitui. Difere de <see cref="ExercePresidenciaAsync"/> porque a vice-presidência
    /// conduz também fora da substituição. Vale só para o trabalho da banca; publicar o resultado e os atos do INEP usam
    /// <see cref="ExercePresidenciaAsync"/>.
    /// </summary>
    Task<bool> ConduzOTrabalhoDaBancaAsync(
        string emissor, string contaId, Guid processoId, VinculosDaBanca banca, DateTimeOffset instante, CancellationToken cancellationToken);

    /// <summary>Se alguém, quem quer que seja, está designado, e a designação vigente, à banca.</summary>
    /// <param name="bancaId">A banca.</param>
    /// <param name="instante">O instante em que a designação precisa estar vigente.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    Task<bool> ExisteDesignacaoVigenteAsync(Guid bancaId, DateTimeOffset instante, CancellationToken cancellationToken);
}
