namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// A definição única de início e de conclusão de fase para a retificação (UNI-REQ-0211, UNI-REQ-0333), medida
/// sobre o cronograma da versão publicada vigente e nunca sobre o documento novo. A fase começou quando
/// <see cref="FasesIniciadas"/> a traz. A fase que declara definitivo está concluída quando todos os definitivos
/// dela foram publicados nela mesma; a que não declara definitivo está concluída quando o período dela termina na
/// versão vigente, inclusive o novo fim de uma prorrogação, e só se ela começou. A fase que começou e passou do fim
/// volta a correr quando uma versão nova prorroga o fim. No instante exato do fim o período ainda corre.
/// </summary>
public sealed record AndamentoDasFases(
    IReadOnlyCollection<FaseCronograma> FasesDaBase, IReadOnlyCollection<EtapaProcesso> EtapasDaBase, DadosDaExecucao Dados)
{
    public AndamentoDaFase Da(FaseCronograma faseDaBase)
    {
        ArgumentNullException.ThrowIfNull(faseDaBase);

        if (!Dados.FasesIniciadas.Contem(faseDaBase.TipoFaseOrigemId))
        {
            return AndamentoDaFase.PorComecar;
        }

        return EstaConcluida(faseDaBase) ? AndamentoDaFase.Concluida : AndamentoDaFase.EmAndamento;
    }

    internal bool FaseConcluida(Guid? faseId, string? chaveDaFase = null) =>
        FasesDaBase.Any(fase => (fase.Id == faseId || fase.Chave.Valor == chaveDaFase)
            && Da(fase) == AndamentoDaFase.Concluida);

    // A definição de conclusão é a mesma do início das fases (ConclusaoDaFase). Aqui só se sabe que a fase já começou e que os
    // itens publicados saíram até o instante da leitura, e é nesse instante que se pergunta se ela já está concluída.
    private bool EstaConcluida(FaseCronograma fase) =>
        ConclusaoDaFase.Instante(Dados.Instante, new JanelaDeTempo(fase.Inicio, fase.Fim), PublicacoesDosDefinitivos(fase)) <= Dados.Instante;

    private List<DateTimeOffset?> PublicacoesDosDefinitivos(FaseCronograma fase)
    {
        Dictionary<Guid, IdentidadeDoItemDoEdital> identidades = IdentidadeDoItemDoEdital.Dos(FasesDaBase, EtapasDaBase);

        return
        [
            .. fase.Produtos
                .Where(static produto => produto.Papel == PapelDaPublicacaoPrevista.Definitivo)
                .Select(definitivo => Dados.ItensPublicados.Contains(identidades[definitivo.Id]) ? (DateTimeOffset?)Dados.Instante : null),
        ];
    }
}
