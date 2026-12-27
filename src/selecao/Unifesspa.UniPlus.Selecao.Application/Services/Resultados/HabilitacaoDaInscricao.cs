namespace Unifesspa.UniPlus.Selecao.Application.Services.Resultados;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

internal sealed record AnaliseDaHabilitacao(TipoDeBanca Assunto, bool Deferida, Guid? BancaId, string? NomeDaBanca, IReadOnlyList<MotivoNoResultadoDto> Motivos)
{
    public override string ToString() => nameof(AnaliseDaHabilitacao);
}

internal sealed record HabilitacaoPublicada(AtoDoProcesso Ato, Guid UltimoAtoId, int ChamadaNumero, Guid VersaoConfiguracaoId,
    FaseCronograma Fase, IReadOnlyList<AnaliseDaHabilitacao> Analises)
{
    public override string ToString() => nameof(HabilitacaoPublicada);
}

/// <summary>Lê a habilitação publicada da inscrição cuja titularidade já foi conferida.</summary>
public sealed class HabilitacaoDaInscricao(
    IResultadosDasAvaliacoesRepository resultados, IPareceresPublicadosDaInscricao pareceres,
    IChamadasPublicadasReader chamadas, IntegrantesDaFamiliaNaChamada integrantes)
{
    internal async Task<IReadOnlyList<HabilitacaoPublicada>> ListarAsync(
        Guid processoId, Guid inscricaoId, IReadOnlyList<AtoDoProcesso> publicados,
        VersoesCitadasNoResultado versoes, CancellationToken cancellationToken)
    {
        IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas = await resultados.ListarDaInscricaoAsync(processoId, inscricaoId, cancellationToken).ConfigureAwait(false);
        if (linhas.Count == 0) return [];
        IReadOnlyList<ChamadaPublicadaView> lidas = await chamadas.DoProcessoAsync(processoId, cancellationToken).ConfigureAwait(false);
        CorrecoesDosAtosDoProcesso correcoes = CorrecoesDosAtosDoProcesso.De(publicados);
        Dictionary<Guid, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>> titulosPorChamada = [];
        List<HabilitacaoPublicada> habilitacoes = [];
        foreach (IGrouping<Guid, ResultadoPublicadoDaAvaliacao> grupo in linhas.GroupBy(static linha => linha.AtoId))
            habilitacoes.Add(await MontarAsync(grupo, publicados, lidas, versoes, correcoes, titulosPorChamada, cancellationToken).ConfigureAwait(false));
        return habilitacoes;
    }

    private async Task<HabilitacaoPublicada> MontarAsync(IGrouping<Guid, ResultadoPublicadoDaAvaliacao> linhas,
        IReadOnlyList<AtoDoProcesso> atosDoProcesso, IReadOnlyList<ChamadaPublicadaView> chamadasDoProcesso,
        VersoesCitadasNoResultado versoes, CorrecoesDosAtosDoProcesso correcoes,
        Dictionary<Guid, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>> titulosPorChamada, CancellationToken cancellationToken)
    {
        AtoDoProcesso ato = atosDoProcesso.Single(item => item.Id == linhas.Key);
        Guid chamadaId = ato.OcorrenciaDaPublicacao?.ChamadaId ?? throw new InvalidOperationException("O resultado publicado não informa a chamada.");
        ChamadaPublicadaView chamada = chamadasDoProcesso.Single(item => item.ChamadaId == chamadaId);
        ConfiguracaoVigente versao = await versoes.LerAsync(chamada.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<MotivoDeDecisaoDoProcesso> escolhidos = await versoes.ListarMotivosAsync(versao, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ParecerPublicadoDaInscricao> lidos = await pareceres.ListarAsync([.. linhas], cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos = await TitulosAsync(lidos, linhas.First().InscricaoId, chamada, versao, titulosPorChamada, cancellationToken).ConfigureAwait(false);
        FaseCronograma fase = versao.Configuracao.Cronograma.CronogramaFases.Single(f => f.Chave.Valor == chamada.FaseChave);
        Guid ultimoAtoId = correcoes.CadeiaDaPublicacao(ato)[^1].Id;
        return new(ato, ultimoAtoId, chamada.Numero, chamada.VersaoConfiguracaoId, fase,
            [.. lidos.Select(p => Analisar(p, ato, chamada, versao, escolhidos, titulos))]);
    }

    private static AnaliseDaHabilitacao Analisar(ParecerPublicadoDaInscricao parecer, AtoDoProcesso ato, ChamadaPublicadaView chamada,
        ConfiguracaoVigente versao, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos)
    {
        if (parecer.Origem == OrigemDoResultadoDaAvaliacao.SemEnvio) return SemEnvio(ato, chamada, versao, motivos);
        Guid bancaId = parecer.BancaId ?? throw new InvalidOperationException("O parecer publicado não informa a banca.");
        BancaNaVersaoPublicada banca = BancaNaVersaoPublicada.Achar(versao, bancaId);
        MotivoNoResultadoDto[] descritos = [.. parecer.Motivos.Select(m => Descrever(m, banca, versao, motivos, Documento(m, bancaId, versao, titulos)))];
        return new(banca.Tipo.Codigo, parecer.Deferida, bancaId, versao.BancasDaUnidade.NomeDa(bancaId) ?? banca.Tipo.Nome, descritos);
    }

    private static MotivoNoResultadoDto Descrever(MotivoNoParecerPublicado motivo, BancaNaVersaoPublicada banca,
        ConfiguracaoVigente versao, IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos, DocumentoNoResultadoDto? documento)
    {
        MotivoDeDecisaoDoProcesso escolhido = banca.Tipo.TiposDeDecisaoJulgados.Where(banca.Tipo.AvaliaODecisao)
            .Select(tipo => motivos.Escolhido(motivo.MotivoId, tipo, banca.Lugar)).OfType<MotivoDeDecisaoDoProcesso>().SingleOrDefault()
            ?? throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "o motivo do parecer");
        return new(escolhido.Codigo.Valor, escolhido.Descricao, motivo.ItensDoEdital, motivo.Texto, documento);
    }

    private async Task<IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>> TitulosAsync(
        IReadOnlyList<ParecerPublicadoDaInscricao> pareceresLidos, Guid inscricaoId, ChamadaPublicadaView chamada,
        ConfiguracaoVigente versao, Dictionary<Guid, IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>> titulosPorChamada,
        CancellationToken cancellationToken)
    {
        if (!pareceresLidos.SelectMany(static p => p.Motivos).Any(static m => m.Documento?.OcorrenciaId is not null)) return new Dictionary<(string Grupo, string OcorrenciaId), string>();
        if (!titulosPorChamada.TryGetValue(chamada.ChamadaId, out IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string>? titulos))
        {
            titulos = await integrantes.TitulosAsync(inscricaoId, chamada.ChamadaId, versao, VisaoDoComprovante.Titular, cancellationToken).ConfigureAwait(false);
            titulosPorChamada.Add(chamada.ChamadaId, titulos);
        }
        return titulos;
    }

    internal static DocumentoNoResultadoDto? Documento(MotivoNoParecerPublicado motivo, Guid bancaId, ConfiguracaoVigente versao,
        IReadOnlyDictionary<(string Grupo, string OcorrenciaId), string> titulos)
    {
        if (motivo.Documento is not { } item) return null;
        if (!versao.Configuracao.Exigencias.DocumentosExigidos.Any(d => d.Id == item.ExigenciaId))
            throw new InvalidOperationException("O documento do parecer não pôde ser identificado.");
        DocumentoRecusadoDaPessoa recusado = DocumentosAReenviarDaPessoa.Descrever(versao.Configuracao.Exigencias, [new(item, bancaId)]).Single();
        string? pessoa = IntegrantesDaFamiliaNaChamada.TituloDoDocumento(recusado, titulos);
        if (item.OcorrenciaId is not null && pessoa is null)
            throw new InvalidOperationException("O documento do parecer não pôde ser identificado.");
        return new(recusado.Documento.NomeDoDocumento, pessoa);
    }

    private static AnaliseDaHabilitacao SemEnvio(AtoDoProcesso ato, ChamadaPublicadaView chamada, ConfiguracaoVigente versao,
        IReadOnlyList<MotivoDeDecisaoDoProcesso> motivos)
    {
        HashSet<LugarDaDecisao> lugares = LugaresDoItem(ato, chamada, versao);
        MotivoNoResultadoDto[] escolhidos = [.. ResultadoDeQuemNaoEnviou.Motivos(motivos, lugares)
            .Select(static m => new MotivoNoResultadoDto(m.Codigo, m.Descricao, [], null, null))];
        if (escolhidos.Length == 0)
            escolhidos = [new(OrigemDoResultadoDaAvaliacao.SemEnvio.Codigo(), OrigemDoResultadoDaAvaliacao.SemEnvio.Rotulo(), [], null, null)];
        return new(TipoDeBanca.AnaliseDocumental, false, null, null, escolhidos);
    }

    private static HashSet<LugarDaDecisao> LugaresDoItem(AtoDoProcesso ato, ChamadaPublicadaView chamada, ConfiguracaoVigente versao)
    {
        ConfiguracaoPublicada configuracao = versao.Configuracao;
        Dictionary<Guid, IdentidadeDoItemDoEdital> identidades = IdentidadeDoItemDoEdital.Dos(
            configuracao.Cronograma.CronogramaFases, configuracao.Avaliacao.Etapas);
        PreliminarConsolidado item = PreliminaresConsolidados.DaFaseDaChamada(configuracao, chamada.FaseChave)
            .SingleOrDefault(p => identidades[p.ItemId].Chave == ato.OcorrenciaDaPublicacao?.ItemDoEdital)
            ?? throw DadoAusenteNaVersao.Erro(versao.VersaoConfiguracaoId, "o item do resultado publicado");
        return [.. item.BancasDeMeritoIds.Select(id => BancaNaVersaoPublicada.Achar(versao, id))
            .Where(static banca => banca.Tipo.AvaliaODecisao(TipoMotivoDeDecisao.AnaliseDocumental))
            .Select(static banca => banca.Lugar)];
    }
}
