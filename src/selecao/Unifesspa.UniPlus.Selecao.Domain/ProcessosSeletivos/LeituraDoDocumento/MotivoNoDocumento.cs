namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Um motivo de decisão como o documento o traz: o lugar pela chave da fase ou pela chave da etapa (a forma do documento exige
/// exatamente uma das duas), o tipo de decisão e o código do motivo como foram escritos, e a justificativa da inclusão. A posição é a
/// do motivo na lista enviada e monta o caminho do item no documento, mesmo depois de o domínio reordenar as declarações. Os campos só
/// de leitura (descrição, subclassificação, sentido e versão de entrada) não são lidos: valem o código e o catálogo vivo. O lugar da
/// decisão só se resolve na montagem da configuração declarada, que liga a chave à fase ou à etapa do documento.
/// </summary>
/// <param name="PosicaoNoDocumento">A posição do motivo na lista enviada.</param>
/// <param name="FaseChave">A chave da fase do cronograma em que o motivo vale; ausente é nulo.</param>
/// <param name="EtapaChave">A chave da etapa em que o motivo vale; ausente é nulo.</param>
/// <param name="TipoDeDecisaoCodigo">O código do tipo de decisão como foi escrito; ausente é nulo.</param>
/// <param name="Codigo">O código do motivo como foi escrito; ausente é nulo.</param>
/// <param name="JustificativaDaInclusao">A justificativa como veio; ausente é nulo.</param>
public sealed record MotivoNoDocumento(
    int PosicaoNoDocumento,
    string? FaseChave,
    string? EtapaChave,
    string? TipoDeDecisaoCodigo,
    string? Codigo,
    string? JustificativaDaInclusao)
{
    internal LugarDaDecisao? LugarEm(CronogramaDeclarado cronograma, AvaliacaoDeclarada avaliacao)
    {
        FaseCronograma? fase = cronograma.CronogramaFases.FirstOrDefault(f => f.Chave.Valor == FaseChave);
        if (fase is not null) return LugarDaDecisao.DaFase(fase.TipoFaseOrigemId);
        EtapaProcesso? etapa = avaliacao.Etapas.FirstOrDefault(e => e.Chave.Valor == EtapaChave);
        return etapa is null ? null : LugarDaDecisao.DaEtapa(etapa.Id);
    }
}
