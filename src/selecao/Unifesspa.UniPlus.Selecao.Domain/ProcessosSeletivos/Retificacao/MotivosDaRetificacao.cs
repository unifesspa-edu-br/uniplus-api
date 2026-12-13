namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Confere os motivos publicados e os incluídos em partes novas.</summary>
public static class MotivosDaRetificacao
{
    private const string Lista = "/motivosDeDecisao";

    public static IReadOnlyList<FieldError> Conferir(IReadOnlyList<MotivoNoDocumento> motivosDaBase,
        IReadOnlyList<MotivoNoDocumento> motivosEnviados, AlteracoesDoDocumento alteracoes)
    {
        ArgumentNullException.ThrowIfNull(motivosDaBase);
        ArgumentNullException.ThrowIfNull(motivosEnviados);
        ArgumentNullException.ThrowIfNull(alteracoes);
        List<MotivoNoDocumento> restantes = [.. motivosDaBase];
        List<FieldError> recusas = [];
        foreach (MotivoNoDocumento motivo in motivosEnviados)
            ConferirEnviado(motivo, restantes, alteracoes, recusas);
        if (restantes.Count > 0) recusas.Add(Recusa(Lista));
        return recusas;
    }

    private static void ConferirEnviado(MotivoNoDocumento motivo, List<MotivoNoDocumento> restantes,
        AlteracoesDoDocumento alteracoes, List<FieldError> recusas)
    {
        int indice = restantes.FindIndex(anterior => MesmaIdentidade(anterior, motivo));
        if (indice < 0 && !EmParteNova(motivo, alteracoes)) recusas.Add(Recusa($"{Lista}/{motivo.PosicaoNoDocumento}"));
        if (indice < 0) return;
        if (restantes[indice].JustificativaDaInclusao != motivo.JustificativaDaInclusao)
            recusas.Add(Recusa($"{Lista}/{motivo.PosicaoNoDocumento}"));
        restantes.RemoveAt(indice);
    }

    internal static bool MesmaIdentidade(MotivoNoDocumento a, MotivoNoDocumento b) =>
        a.FaseChave == b.FaseChave && a.EtapaChave == b.EtapaChave
        && a.TipoDeDecisaoCodigo == b.TipoDeDecisaoCodigo && a.Codigo == b.Codigo;

    private static bool EmParteNova(MotivoNoDocumento motivo, AlteracoesDoDocumento alteracoes) =>
        alteracoes.Itens.Any(item => item.Tipo == TipoDaAlteracao.ParteIncluida && item.Campo is null
            && ((item.Bloco == "/cronograma/fases" && motivo.FaseChave is not null && item.Chave == motivo.FaseChave)
                || (item.Bloco == "/etapas" && motivo.EtapaChave is not null && item.Chave == motivo.EtapaChave)));

    private static FieldError Recusa(string ponteiro) => new(ponteiro, new DomainError(
        RetificacaoErrorCodes.AlteracaoAindaNaoAceita, "A retificação só aceita incluir motivos de decisão em fases ou etapas novas."));
}
