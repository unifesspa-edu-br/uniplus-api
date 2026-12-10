namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A retificação que muda a regra ou os dados de entrada de um resultado preliminar já publicado exige novo
/// preliminar, em novo ciclo, antes do definitivo (UNI-REQ-0157, UNI-REQ-0282).
/// </summary>
/// <remarks>
/// <para>
/// O preliminar elegível é o da versão publicada, já publicado, cujo ciclo segue aberto: nenhum dos definitivos
/// que o fecham foi publicado (o mesmo pareamento de <see cref="ConferenciaDoCicloRecursalAberto"/>). O sistema não
/// sabe o que é dado de entrada de cada tipo de ato; por isso o piso é calculado do documento
/// (<see cref="PisoDoCicloNovo"/>, sobre <see cref="EntradaDoPreliminar"/>) e o bloco da retificação declara os
/// ciclos novos, ao menos o piso, e pode declarar mais.
/// </para>
/// <para>
/// As recusas se acumulam (ADR-0125). Primeiro vem o piso que não foi declarado, sem campo, pelo código do tipo de ato e
/// depois pela identidade do item; a mensagem cita o tipo de ato pelo nome e o lugar. Depois vem o declarado que não tem
/// preliminar publicado com ciclo aberto (inclusive o que não existe na versão publicada e o declarado como definitivo),
/// no item do pedido (<c>ciclosNovos[i]</c>), pela posição no pedido. Os ciclos novos são declarados no pedido da
/// retificação, e não no documento da configuração.
/// </para>
/// </remarks>
public static class ConferenciaDoCicloNovoDaRetificacao
{
    /// <param name="fasesDaBase">As fases da versão publicada vigente.</param>
    /// <param name="etapasDaBase">As etapas da versão publicada vigente.</param>
    /// <param name="fasesNovas">As fases do cronograma que a retificação propõe.</param>
    /// <param name="etapasNovas">As etapas do cronograma que a retificação propõe.</param>
    /// <param name="declarados">Os ciclos novos que o pedido declara, resolvidos aqui contra a versão publicada.</param>
    /// <param name="dados">O que a execução já fez, lido depois da trava.</param>
    /// <param name="nomesDaVersaoPublicada">Os nomes que a cópia de cada tipo de ato guarda na versão publicada, e não os do catálogo vigente.</param>
    public static IReadOnlyList<FieldError> Conferir(
        IReadOnlyCollection<FaseCronograma> fasesDaBase,
        IReadOnlyCollection<EtapaProcesso> etapasDaBase,
        IReadOnlyCollection<FaseCronograma> fasesNovas,
        IReadOnlyCollection<EtapaProcesso> etapasNovas,
        CiclosNovosDeclarados declarados,
        DadosDaExecucao dados,
        NomesDosTiposDeAto nomesDaVersaoPublicada)
    {
        ArgumentNullException.ThrowIfNull(fasesDaBase);
        ArgumentNullException.ThrowIfNull(etapasDaBase);
        ArgumentNullException.ThrowIfNull(fasesNovas);
        ArgumentNullException.ThrowIfNull(etapasNovas);
        ArgumentNullException.ThrowIfNull(declarados);
        ArgumentNullException.ThrowIfNull(dados);
        ArgumentNullException.ThrowIfNull(nomesDaVersaoPublicada);

        HashSet<IdentidadeDoItemDoEdital> abertos = PreliminaresComCicloAberto(fasesDaBase, etapasDaBase, dados.ItensPublicados);
        IEnumerable<IdentidadeDoItemDoEdital> piso = PisoDoCicloNovo.Preliminares(fasesDaBase, etapasDaBase, fasesNovas, etapasNovas, abertos);
        RecusasDoCicloNovo recusas = new(fasesDaBase, etapasDaBase, nomesDaVersaoPublicada);

        return [.. recusas.DoPisoNaoDeclarado(piso, declarados.ItensNaVersao(fasesDaBase, etapasDaBase)), .. recusas.DosDeclaradosSemCicloAberto(declarados, abertos)];
    }

    internal static HashSet<IdentidadeDoItemDoEdital> PreliminaresComCicloAberto(
        IReadOnlyCollection<FaseCronograma> fasesDaBase, IReadOnlyCollection<EtapaProcesso> etapasDaBase, IReadOnlySet<IdentidadeDoItemDoEdital> itensPublicados) =>
        [.. ConferenciaDoCicloRecursalAberto.CiclosAbertos(fasesDaBase, etapasDaBase, itensPublicados).Select(static ciclo => ciclo.Preliminar)];
}
