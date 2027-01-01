namespace Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Readers;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

public sealed class PareceresPublicadosDaInscricao(
    IAvaliacoesDaConvocacaoRepository avaliacoes, ICifradorDoParecer cifrador, IAgendaDasBancasRepository agenda)
    : IPareceresPublicadosDaInscricao
{
    public async Task<IReadOnlyList<ParecerPublicadoDaInscricao>> ListarAsync(
        IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(linhas);
        Guid[] ids = [.. linhas.Where(static linha => linha.Avaliacao is not null).Select(static linha => linha.Avaliacao!.ParecerId)];
        IReadOnlyList<ParecerDaBanca> pareceres = await avaliacoes.ListarPareceresAsync(ids, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, ParecerDaBanca> porId = pareceres.ToDictionary(static parecer => parecer.Id);
        foreach (ResultadoPublicadoDaAvaliacao linha in linhas) Validar(linha, porId);
        IReadOnlyList<DecisoesDoParecer> decisoes = pareceres.Count == 0 ? []
            : await cifrador.DecifrarDecisoesAsync(pareceres, cancellationToken).ConfigureAwait(false);
        Dictionary<Guid, DecisoesDoParecer> porParecer = decisoes.ToDictionary(static d => d.Conteudo.ParecerId);
        Dictionary<Guid, Guid> motivosDasFaltas = [];
        foreach (FaltaPublicadaDaAvaliacao falta in linhas.Select(static linha => linha.Falta).OfType<FaltaPublicadaDaAvaliacao>())
            motivosDasFaltas[falta.PresencaId] = await agenda.LerMotivoDaFaltaPublicadaAsync(falta, cancellationToken).ConfigureAwait(false);
        return [.. linhas.Select(linha => Ler(linha, porId, porParecer, motivosDasFaltas))];
    }

    private static void Validar(ResultadoPublicadoDaAvaliacao linha, Dictionary<Guid, ParecerDaBanca> pareceres)
    {
        if (linha.Origem == OrigemDoResultadoDaAvaliacao.SemEnvio && linha.Avaliacao is null)
            return;
        if (linha.Origem == OrigemDoResultadoDaAvaliacao.Falta && linha.Falta is not null && linha.Avaliacao is null)
            return;
        if (linha.Origem != OrigemDoResultadoDaAvaliacao.Parecer)
            throw new InvalidOperationException("O resultado publicado tem origem inválida.");
        AvaliacaoComParecerPublicado avaliacao = linha.Avaliacao ?? throw new InvalidOperationException("O resultado publicado não tem parecer.");
        _ = ParecerDaAvaliacao(avaliacao, pareceres);
    }

    private static ParecerPublicadoDaInscricao Ler(ResultadoPublicadoDaAvaliacao linha,
        Dictionary<Guid, ParecerDaBanca> pareceres, Dictionary<Guid, DecisoesDoParecer> decisoes, Dictionary<Guid, Guid> faltas)
    {
        if (linha.Origem == OrigemDoResultadoDaAvaliacao.SemEnvio) return new(null, false, [], linha.Origem);
        if (linha.Falta is { } falta)
            return new(falta.BancaId, false, [new(faltas[falta.PresencaId], [], null)], linha.Origem);
        AvaliacaoComParecerPublicado avaliacao = linha.Avaliacao!;
        ParecerDaBanca parecer = pareceres[avaliacao.ParecerId];
        DecisoesDoParecer decisao = decisoes[parecer.Id];
        ConteudoDoParecer conteudo = decisao.Conteudo;
        List<MotivoNoParecerPublicado> motivos = [];
        if (conteudo.MotivoId is { } motivoId)
            motivos.Add(new(motivoId, conteudo.ItensDoEdital, conteudo.Texto));
        AcrescentarMotivos(parecer, decisao, motivos);
        if (motivos.Count == 0)
            throw new InvalidOperationException("O parecer publicado não tem motivo para o resultado.");
        return new(avaliacao.BancaId, conteudo.Deferida, motivos);
    }

    private static ParecerDaBanca ParecerDaAvaliacao(AvaliacaoComParecerPublicado avaliacao, Dictionary<Guid, ParecerDaBanca> pareceres) =>
        pareceres.TryGetValue(avaliacao.ParecerId, out ParecerDaBanca? parecer) && parecer.AvaliacaoId == avaliacao.AvaliacaoId
            ? parecer
            : throw new InvalidOperationException("O parecer do resultado publicado não foi encontrado para a avaliação.");

    private static void AcrescentarMotivos(ParecerDaBanca parecer, DecisoesDoParecer decisao, List<MotivoNoParecerPublicado> motivos)
    {
        Dictionary<Guid, ConteudoDoItemDoParecer> conteudos = decisao.Documentos.ToDictionary(static item => item.ItemDoParecerId);
        foreach (ItemDoParecer item in parecer.Itens)
        {
            ConteudoDoItemDoParecer conteudo = conteudos[item.Id];
            if (conteudo.Resultado == ResultadoDoItemDoParecer.NaoAceito)
                motivos.Add(new(conteudo.MotivoId ?? throw new InvalidOperationException("O documento não aceito não tem motivo."),
                    conteudo.ItensDoEdital, conteudo.Texto, new(item.ExigenciaId, item.OcorrenciaId, conteudo)));
        }
    }
}
