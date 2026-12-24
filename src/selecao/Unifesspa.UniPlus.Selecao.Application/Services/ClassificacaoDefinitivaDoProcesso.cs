namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Entrega o que decidiu o cálculo que o resultado definitivo da classificação publicou (ADR-0196).</summary>
/// <remarks>
/// A nota sai com as casas da versão do edital que o cálculo leu, ainda que outra vigore hoje. A falha de leitura interrompe: nunca se
/// responde que não há definitivo por não ter conseguido ler.
/// </remarks>
internal sealed class ClassificacaoDefinitivaDoProcesso(
    LeituraDoDefinitivoDaClassificacao definitivos, ILeitorDasVagasDoCalculo calculos, ConfiguracaoVigenteDoProcesso configuracoes,
    IComprovanteDaInscricaoRepository comprovantes) : IClassificacaoDefinitivaPublicada
{
    public async Task<DefinitivoPublicado> LerAsync(Guid processoSeletivoId, CancellationToken cancellationToken = default) =>
        await definitivos.LerAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false) switch
        {
            ResultadoPublicadoDoItem.NaoPublicado => new(SituacaoDoDefinitivo.SemDefinitivo, Classificacao: null),
            ResultadoPublicadoDoItem.SemCalculo => new(SituacaoDoDefinitivo.SemCalculo, Classificacao: null),
            ResultadoPublicadoDoItem.ComCalculo publicado => new(SituacaoDoDefinitivo.ComCalculo,
                await ClassificacaoAsync(processoSeletivoId, publicado, cancellationToken).ConfigureAwait(false)),
            _ => throw new InvalidOperationException("Situação desconhecida do resultado definitivo."),
        };

    public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<string>>> ModalidadesConcorridasAsync(
        Guid processoSeletivoId, Guid ofertaCursoId, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        ResultadoPublicadoDoItem.ComCalculo publicado = await PublicadoComCalculoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);

        return await calculos.ModalidadesAsync(publicado.CalculoId, ofertaCursoId, inscricaoIds, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyDictionary<Guid, bool>> SolicitacoesDoFadaAsync(
        Guid processoSeletivoId, string dadoDeElegibilidade, IReadOnlyCollection<Guid> inscricaoIds, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inscricaoIds);
        ExigirDadoLegivelNoComprovante(dadoDeElegibilidade);
        ResultadoPublicadoDoItem.ComCalculo publicado = await PublicadoComCalculoAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false);
        VagasDoCalculo calculo = await CalculoConcluidoAsync(processoSeletivoId, publicado.CalculoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> noCalculo = await calculos
            .InscricoesDoCalculoAsync(publicado.CalculoId, inscricaoIds, cancellationToken).ConfigureAwait(false);

        return await comprovantes
            .ObterRespostasSimNoInstanteAsync(noCalculo, dadoDeElegibilidade, calculo.CalculadoEm, cancellationToken).ConfigureAwait(false);
    }

    private async Task<ClassificacaoDefinitiva> ClassificacaoAsync(
        Guid processoSeletivoId, ResultadoPublicadoDoItem.ComCalculo publicado, CancellationToken cancellationToken)
    {
        VagasDoCalculo calculo = await CalculoConcluidoAsync(processoSeletivoId, publicado.CalculoId, cancellationToken).ConfigureAwait(false);
        Result<ConfiguracaoVigente> lida = await configuracoes
            .LerDaVersaoAsync(processoSeletivoId, calculo.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        ConfiguracaoPublicada edital = lida.IsSuccess
            ? lida.Value!.Configuracao
            : throw new InvalidOperationException($"A versão do edital que o cálculo {publicado.CalculoId} leu não pôde ser lida ({lida.Error!.Code}).");
        int casas = PrecisaoDaNotaDoEdital.Da(edital.Avaliacao.Classificacao)?.Casas
            ?? throw new InvalidOperationException("A versão do edital que o cálculo leu não declara a precisão da nota final.");

        return new(publicado.AtoId,
            [.. calculo.Classificados.Select(classificado => Classificado(classificado, casas, ofereceAcrescimo: edital.Vagas.Fada is not null))],
            [.. calculo.Cursos.Select(static curso => new VagasDoCurso(curso.OfertaCursoOrigemId, curso.Ofertadas, curso.SemCandidato))]);
    }

    private static ClassificadoParaAVaga Classificado(ClassificadoNoCalculo classificado, int casas, bool ofereceAcrescimo) => new(
        classificado.InscricaoId, classificado.OfertaCursoOrigemId, classificado.ModalidadeUtilizada, classificado.ModalidadeDaVaga,
        classificado.OrdemDoPreenchimento,
        new(classificado.Posicao, HashCanonicalComputer.SerializeDecimalCanonical(classificado.NotaFinal, casas),
            ofereceAcrescimo ? classificado.AcrescimoAplicado : null));

    private async Task<ResultadoPublicadoDoItem.ComCalculo> PublicadoComCalculoAsync(Guid processoSeletivoId, CancellationToken cancellationToken) =>
        await definitivos.LerAsync(processoSeletivoId, cancellationToken).ConfigureAwait(false) as ResultadoPublicadoDoItem.ComCalculo
        ?? throw new InvalidOperationException($"O processo {processoSeletivoId} não tem resultado definitivo publicado com cálculo.");

    private async Task<VagasDoCalculo> CalculoConcluidoAsync(Guid processoSeletivoId, Guid calculoId, CancellationToken cancellationToken) =>
        await calculos.LerAsync(processoSeletivoId, calculoId, cancellationToken).ConfigureAwait(false) is { Situacao: SituacaoDoCalculo.Concluido } calculo
            ? calculo
            : throw new InvalidOperationException($"O cálculo {calculoId}, que o resultado definitivo publicou, não é um cálculo concluído do processo {processoSeletivoId}.");

    // A consulta do comprovante não decifra: para o dado de cifra individual, ela responderia que ninguém pediu.
    private static void ExigirDadoLegivelNoComprovante(string dado)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(dado);
        if (DefinicaoDaResposta.EhDadoComCifraIndividual(dado))
        {
            throw new InvalidOperationException($"O dado {dado} tem cifra individual e não pode ser lido pelo comprovante.");
        }
    }
}
