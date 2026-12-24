namespace Unifesspa.UniPlus.Selecao.Application.Services.ResultadoDaChamada;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.Convocacoes;
using Unifesspa.UniPlus.Selecao.Domain.Errors;

/// <summary>O que falta para o resultado de uma chamada poder ser publicado.</summary>
internal sealed record SituacaoDoResultado(IReadOnlyList<FieldError> Impedimentos);

/// <summary>
/// O envio, o encaminhamento e os pareceres de todos os convocados de uma chamada.
/// </summary>
public sealed class ConferenciaDoQueImpedeOResultado(
    AnalisesDosConvocados analises, IResolvedorFusoInstitucional fusos, EnvioDosConvocados envios)
{
    internal async Task<Result<SituacaoDoResultado>> ConferirAsync(
        ChamadaLocalizada chamada, FormulariosDaChamada envio, CancellationToken cancellationToken)
    {
        // Com o envio aberto, quem falta ir à banca e o que falta avaliar ainda mudam: a recusa é uma só.
        if (envio.EnvioAberto(chamada.Origem.Instante)) return EnvioAberto(envio);
        // Quem não concluiu o envio não vai a banca alguma: o resultado é a própria falta, e não há avaliação a esperar.
        IReadOnlySet<Guid> semEnvio = await envios
            .SemConcluirAsync(chamada, envio, chamada.InscricoesConvocadas, cancellationToken).ConfigureAwait(false);
        Guid[] enviaram = [.. chamada.InscricoesConvocadas.Where(inscricaoId => !semEnvio.Contains(inscricaoId))];
        Result<ILookup<Guid, AnaliseDoConvocado>> daChamada = await analises
            .ListarAsync(chamada, enviaram, cancellationToken).ConfigureAwait(false);
        return daChamada.IsFailure
            ? Result<SituacaoDoResultado>.Failure(daChamada.Error!)
            : Result<SituacaoDoResultado>.Success(Situacao(enviaram, daChamada.Value!));
    }

    private Result<SituacaoDoResultado> EnvioAberto(FormulariosDaChamada envio)
    {
        Result<TimeZoneInfo> fuso = fusos.Resolver();
        return fuso.IsFailure
            ? Result<SituacaoDoResultado>.Failure(fuso.Error!)
            : Result<SituacaoDoResultado>.Success(
                new([new FieldError(null, ResultadoDaChamadaErrors.EnvioEmAberto(envio.FimDoEnvio(), fuso.Value!))]));
    }

    private static SituacaoDoResultado Situacao(IReadOnlyCollection<Guid> convocados, ILookup<Guid, AnaliseDoConvocado> porPessoa)
    {
        AnaliseDoConvocado[] todas = [.. porPessoa.SelectMany(static daPessoa => daPessoa)];
        // Quem não passa por nenhuma banca do resultado também impede: publicado, ficaria sem resultado sem ninguém ver.
        int semBanca = convocados.Count(inscricaoId =>
            !porPessoa.Contains(inscricaoId) || porPessoa[inscricaoId].Any(static analise => analise.AvaliacaoId is null));
        int semParecer = todas.Count(static analise => analise.AvaliacaoId is not null && analise.ParecerVigenteId is null);
        List<FieldError> impedimentos = [];
        if (semBanca > 0) impedimentos.Add(new(null, ResultadoDaChamadaErrors.EncaminhamentoPendente(semBanca)));
        if (semParecer > 0) impedimentos.Add(new(null, ResultadoDaChamadaErrors.AvaliacaoPendente(semParecer)));
        return new(impedimentos);
    }
}
