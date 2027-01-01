namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;

/// <summary>A participação de uma pessoa no resultado e as análises dela.</summary>
internal sealed record SituacaoDoConvocado(ParticipacaoNoResultadoPreliminar Participacao, IReadOnlyList<AnaliseDaPessoaDto> Analises)
{
    internal static SituacaoDoConvocado SemEnvio { get; } = new(ParticipacaoNoResultadoPreliminar.SemEnvio, []);

    /// <summary>Quem ainda não concluiu o envio, com o prazo aberto: pode enviar, e não há o que mostrar das análises.</summary>
    internal static SituacaoDoConvocado AindaPodeEnviar { get; } = new(ParticipacaoNoResultadoPreliminar.Pendente, []);

    public override string ToString() => nameof(SituacaoDoConvocado);
}

/// <summary>
/// Em que ponto está cada pessoa de uma página do resultado. É dado sensível e decifra pareceres: só o chama quem já decidiu e registrou o
/// acesso.
/// </summary>
public sealed class ParticipacaoDosConvocados(
    EnvioDosConvocados envios, AnalisesDosConvocados analisesDosConvocados, LeituraDosPareceresDosConvocados leituraDosPareceres)
{
    internal async Task<Result<IReadOnlyDictionary<Guid, SituacaoDoConvocado>>> ApurarAsync(
        ChamadaLocalizada chamada, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken)
    {
        Result<FormulariosDaChamada> envio = FormulariosDaConvocacao.DaChamada(PedidoDaChamada.De(chamada.Chamada), chamada.Origem.Versoes);
        if (envio.IsFailure) return Falha(envio.Error!);
        (IReadOnlySet<Guid> semConcluir, SituacaoDoConvocado semOEnvio) =
            await QuemNaoConcluiuAsync(chamada, envio.Value!, inscricaoIds, cancellationToken).ConfigureAwait(false);
        Guid[] comEnvio = [.. inscricaoIds.Where(inscricaoId => !semConcluir.Contains(inscricaoId))];
        Result<ILookup<Guid, AnaliseDoConvocado>> analises =
            await analisesDosConvocados.ListarAsync(chamada, comEnvio, cancellationToken).ConfigureAwait(false);
        if (analises.IsFailure) return Falha(analises.Error!);
        PareceresDosConvocados pareceres = await leituraDosPareceres
            .LerAsync(chamada, analises.Value!.SelectMany(static daPessoa => daPessoa), cancellationToken).ConfigureAwait(false);

        return Result<IReadOnlyDictionary<Guid, SituacaoDoConvocado>>.Success(inscricaoIds.ToDictionary(static id => id,
            id => semConcluir.Contains(id) ? semOEnvio : ComEnvio(analises.Value![id], pareceres)));
    }

    private async Task<(IReadOnlySet<Guid> Inscricoes, SituacaoDoConvocado Situacao)> QuemNaoConcluiuAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken) => (
        await envios.SemConcluirAsync(chamada, envio, inscricaoIds, cancellationToken).ConfigureAwait(false),
        envio.EnvioAberto(chamada.Origem.Instante) ? SituacaoDoConvocado.AindaPodeEnviar : SituacaoDoConvocado.SemEnvio);

    // Quem nenhuma banca do resultado avalia fica pendente: a conferência o conta entre os que impedem, e é nesta lista que ele é achado.
    private static SituacaoDoConvocado ComEnvio(IEnumerable<AnaliseDoConvocado> daPessoa, PareceresDosConvocados pareceres)
    {
        AnaliseDoConvocado[] analises = [.. daPessoa];
        return new(analises.Length > 0 && analises.All(static analise => analise.Concluida)
                ? ParticipacaoNoResultadoPreliminar.Avaliada
                : ParticipacaoNoResultadoPreliminar.Pendente,
            [.. analises.Select(analise => Analise(analise, pareceres))]);
    }

    private static AnaliseDaPessoaDto Analise(AnaliseDoConvocado analise, PareceresDosConvocados pareceres)
    {
        CodigoComRotulo<TipoDeBanca> assunto = CodigoComRotulo<TipoDeBanca>.De(analise.Tipo);
        if (analise.Falta is { } falta)
            return new(assunto, CodigoComRotulo<SituacaoDaAnaliseDaPessoa>.De(SituacaoDaAnaliseDaPessoa.Indeferida),
                [.. pareceres.MotivoDaFalta(falta.MotivoId, analise.Lugar)
                    .Select(static motivo => new MotivoDaAnaliseDto(motivo.Motivo.Codigo.Valor, motivo.Motivo.Descricao, motivo.ItensDoEdital))]);
        return analise.ParecerVigenteId is not { } parecerId
            ? new(assunto, CodigoComRotulo<SituacaoDaAnaliseDaPessoa>.De(SituacaoDaAnaliseDaPessoa.Pendente), [])
            : new(assunto,
                CodigoComRotulo<SituacaoDaAnaliseDaPessoa>.De(
                    pareceres.Deferido(parecerId) ? SituacaoDaAnaliseDaPessoa.Deferida : SituacaoDaAnaliseDaPessoa.Indeferida),
                [.. pareceres.Motivos(parecerId, analise.Lugar)
                    .Select(static motivo => new MotivoDaAnaliseDto(motivo.Motivo.Codigo.Valor, motivo.Motivo.Descricao, motivo.ItensDoEdital))]);
    }

    private static Result<IReadOnlyDictionary<Guid, SituacaoDoConvocado>> Falha(DomainError erro) =>
        Result<IReadOnlyDictionary<Guid, SituacaoDoConvocado>>.Failure(erro);
}
