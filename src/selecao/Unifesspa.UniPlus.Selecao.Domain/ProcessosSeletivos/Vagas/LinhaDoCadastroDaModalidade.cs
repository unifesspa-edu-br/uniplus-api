namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;

public static class LinhaDoCadastroDaModalidade
{
    public static IReadOnlyList<string> Destinos(ModalidadeSelecionada modalidade)
    {
        ArgumentNullException.ThrowIfNull(modalidade);
        return modalidade.RegraRemanejamento switch
        {
            RegraRemanejamentoModalidade.DestinoUnico => [modalidade.RemanejamentoDestino!],
            RegraRemanejamentoModalidade.Cruzado => new[] { modalidade.RemanejamentoPar, modalidade.RemanejamentoFallback }.OfType<string>().ToArray(),
            _ => [],
        };
    }
}
