namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Confere as mudanças nos motivos contra o andamento da versão publicada.</summary>
public static class ConferenciaDosMotivosDaRetificacao
{
    public const int JustificativaMaxLength = 1000;
    private const string Lista = "/motivosDeDecisao";

    internal static IReadOnlyList<FieldError> Conferir(MudancaNosMotivos mudanca, AndamentoDasFases andamento)
    {
        MotivoComLugar[] incluidos = [.. Ordenar(mudanca.Incluidos)];
        MotivoNoDocumento[] semLugar = [.. mudanca.SemLugar.OrderBy(static m => m.FaseChave is null)
            .ThenBy(static m => m.FaseChave ?? m.EtapaChave, StringComparer.Ordinal)
            .ThenBy(static m => m.Codigo, StringComparer.Ordinal)];
        return [.. Ordenar(mudanca.Retirados).Where(m => !MudancaNosMotivos.AceitaRetirada(m, andamento.Dados.FasesIniciadas)).Select(Retirada),
            .. incluidos.Select(static m => m.Motivo).Concat(semLugar).Select(Justificativa).OfType<FieldError>(),
            .. incluidos.Where(m => andamento.Dados.FasesIniciadas.AvaliacaoComecou(m.Lugar)).Select(AvaliacaoIniciada),
            .. semLugar.Select(SemLugar)];
    }

    private static IOrderedEnumerable<MotivoComLugar> Ordenar(IEnumerable<MotivoComLugar> motivos) =>
        motivos.OrderBy(static m => m.Lugar.EtapaProcessoId is not null)
            .ThenBy(static m => m.Lugar.TipoFaseOrigemId ?? m.Lugar.EtapaProcessoId)
            .ThenBy(static m => m.Motivo.Codigo, StringComparer.Ordinal);

    private static FieldError SemLugar(MotivoNoDocumento motivo) => new(
        $"{Lista}/{motivo.PosicaoNoDocumento}/{(motivo.FaseChave is null ? "etapaChave" : "faseChave")}",
        new DomainError(MotivoDeDecisaoErrorCodes.FaseOuEtapaNaoEncontrada, "A fase ou a etapa informada não existe neste processo."));

    private static FieldError Retirada(MotivoComLugar motivo) => new(Lista, new DomainError(
        MotivoDeDecisaoErrorCodes.AvaliacaoIniciada,
        $"O motivo {motivo.Motivo.Codigo} não pode ser retirado porque a avaliação nesta fase ou etapa já começou."));

    private static FieldError? Justificativa(MotivoNoDocumento motivo) =>
        RecusaDaJustificativa(motivo.JustificativaDaInclusao) is { } recusa
            ? new FieldError($"{Lista}/{motivo.PosicaoNoDocumento}/justificativaDaInclusao", recusa)
            : null;

    private static FieldError AvaliacaoIniciada(MotivoComLugar motivo) => new(
        $"{Lista}/{motivo.Motivo.PosicaoNoDocumento}", new DomainError(MotivoDeDecisaoErrorCodes.AvaliacaoIniciada,
            $"A avaliação de {motivo.Motivo.TipoDeDecisaoCodigo} nesta fase ou etapa já começou; motivo novo não entra mais."));

    private static DomainError? RecusaDaJustificativa(string? justificativa) => justificativa switch
    {
        _ when string.IsNullOrWhiteSpace(justificativa) => new DomainError(MotivoDeDecisaoErrorCodes.JustificativaObrigatoria,
            "Incluir motivo no processo publicado exige justificativa, de uso interno da administração."),
        _ when ValidacaoDoMotivo.TemCaractereNulo(justificativa) => new DomainError(
            MotivoDeDecisaoErrorCodes.JustificativaCaractereInvalido, "A justificativa não pode conter o caractere nulo."),
        _ when justificativa.Trim().Length > JustificativaMaxLength => new DomainError(
            MotivoDeDecisaoErrorCodes.JustificativaTamanho, $"A justificativa deve ter até {JustificativaMaxLength} caracteres."),
        _ => null,
    };
}
