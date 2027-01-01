namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.ParecerDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>
/// O resultado que o recurso contra uma chamada contesta, como o ato que abriu o prazo o publicou: a linha do ato, o parecer que
/// valia na publicação e os documentos que ele avaliou. Quem avaliou e como votou não se lê.
/// </summary>
public sealed class MontagemDoResultadoContestado(
    LeituraDaPessoaNasBancas leitura, IAvaliacoesDaConvocacaoRepository avaliacoes, ICifradorDoParecer cifrador,
    LeituraDoCadastroContestado cadastros, IMotivoDeDecisaoDoProcessoRepository motivos, IAgendaDasBancasRepository agenda)
{
    /// <summary>Quem chama já abriu o recurso contra o resultado de uma chamada.</summary>
    internal async Task<Result<ResultadoContestadoParaABancaDto>> MontarAsync(
        RecursoAbertoPelaBanca aberto, ResultadoRecorrivel resultado, CancellationToken cancellationToken)
    {
        TipoMotivoDeDecisao tipo = aberto.Julgamento.TipoDeDecisao;
        LugarDaDecisaoDasBancas decisao = LugarDaDecisaoDasBancas.Do(resultado.Envelope.Configuracao, resultado.Recurso, tipo)
            ?? throw new InvalidOperationException($"A decisão contestada do prazo {resultado.Prazo.Id} não se toma num lugar só.");
        IReadOnlyList<ResultadoPublicadoDaAvaliacao> linhas = await leitura
            .LinhasDoAtoAsync(resultado.Ato, aberto.Julgamento.InscricaoId, cancellationToken).ConfigureAwait(false);
        if (linhas.Any(linha => linha.RepresentaResultadoSemEnvio(tipo)))
        {
            return Result<ResultadoContestadoParaABancaDto>.Success(SemEnvio());
        }

        FaltaPublicadaDaAvaliacao? falta = linhas.Select(static linha => linha.Falta).OfType<FaltaPublicadaDaAvaliacao>()
            .SingleOrDefault(item => decisao.Bancas.Contains(item.BancaId));
        if (falta is not null) return await DaFaltaAsync(aberto, falta, decisao.Lugar, cancellationToken).ConfigureAwait(false);
        AvaliacaoComParecerPublicado publicada = linhas.Select(static linha => linha.Avaliacao).OfType<AvaliacaoComParecerPublicado>()
            .Single(avaliacao => decisao.Bancas.Contains(avaliacao.BancaId));

        return await DoParecerAsync(aberto, publicada, decisao.Lugar, cancellationToken).ConfigureAwait(false);
    }

    private static ResultadoContestadoParaABancaDto SemEnvio() => new(
        CodigoComRotulo<SituacaoDoResultadoContestado>.De(SituacaoDoResultadoContestado.SemEnvio),
        Resultado: null, Motivo: null, Justificativa: null, ItensDoEdital: [], Documentos: []);

    // O cadastro vem antes do parecer porque é a leitura dele que registra o acesso: nada se decifra sem o registro.
    private async Task<Result<ResultadoContestadoParaABancaDto>> DoParecerAsync(RecursoAbertoPelaBanca aberto,
        AvaliacaoComParecerPublicado publicada, LugarDaDecisao lugar, CancellationToken cancellationToken)
    {
        Result<CadastroContestado> cadastro = await cadastros.LerAsync(aberto, publicada.AvaliacaoId, publicada.BancaId, cancellationToken).ConfigureAwait(false);
        if (cadastro.IsFailure) { return Result<ResultadoContestadoParaABancaDto>.Failure(cadastro.Error!); }
        ParecerDaBanca parecer = (await avaliacoes.ListarPareceresAsync([publicada.ParecerId], cancellationToken).ConfigureAwait(false)).Single();
        DecisoesDoParecer decisoes = DocumentosDaDecisaoContestada.ParaQuemLe(
            (await cifrador.DecifrarDecisoesAsync([parecer], cancellationToken).ConfigureAwait(false)).Single(), parecer, cadastro.Value!.Cadastro);
        ConfiguracaoVigente versao = cadastro.Value!.Versao;
        IReadOnlyList<MotivoDeDecisaoDoProcesso> daVersao = await motivos.ListarDaVersaoPublicadaAsync(
            aberto.Julgamento.ProcessoSeletivoId, versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false) ?? [];
        Publicacao publicacao = new(versao, daVersao, aberto.Julgamento.TipoDeDecisao, lugar);
        EvidenciaDaDecisao evidencia = await cadastros
            .LerEvidenciaAsync(aberto.Julgamento.InscricaoId, parecer, cancellationToken).ConfigureAwait(false);

        return Result<ResultadoContestadoParaABancaDto>.Success(Montar(publicacao, decisoes,
            DocumentosDaDecisaoContestada.De(parecer, decisoes, cadastro.Value!.Cadastro, evidencia)));
    }

    private async Task<Result<ResultadoContestadoParaABancaDto>> DaFaltaAsync(RecursoAbertoPelaBanca aberto,
        FaltaPublicadaDaAvaliacao falta, LugarDaDecisao lugar, CancellationToken cancellationToken)
    {
        Result<CadastroContestado> cadastro = await cadastros.LerAsync(aberto, falta.AvaliacaoId, falta.BancaId, cancellationToken).ConfigureAwait(false);
        if (cadastro.IsFailure) return Result<ResultadoContestadoParaABancaDto>.Failure(cadastro.Error!);
        Guid motivoId = await agenda.LerMotivoDaFaltaPublicadaAsync(falta, cancellationToken).ConfigureAwait(false);
        ConfiguracaoVigente versao = cadastro.Value!.Versao;
        IReadOnlyList<MotivoDeDecisaoDoProcesso> escolhidos = await motivos.ListarDaVersaoPublicadaAsync(
            aberto.Julgamento.ProcessoSeletivoId, versao.NumeroDaVersao, cancellationToken).ConfigureAwait(false) ?? [];
        Publicacao publicacao = new(versao, escolhidos, aberto.Julgamento.TipoDeDecisao, lugar);
        return Result<ResultadoContestadoParaABancaDto>.Success(new(
            CodigoComRotulo<SituacaoDoResultadoContestado>.De(SituacaoDoResultadoContestado.Falta),
            CodigoComRotulo<ResultadoDoParecer>.De(ResultadoDoParecer.Indeferida), publicacao.Motivo(motivoId), null, [], []));
    }

    private static ResultadoContestadoParaABancaDto Montar(
        Publicacao publicacao, DecisoesDoParecer decisoes, IReadOnlyList<DocumentoContestado> documentos) => new(
        CodigoComRotulo<SituacaoDoResultadoContestado>.De(SituacaoDoResultadoContestado.Parecer),
        CodigoComRotulo<ResultadoDoParecer>.De(decisoes.Conteudo.Deferida ? ResultadoDoParecer.Deferida : ResultadoDoParecer.Indeferida),
        publicacao.Motivo(decisoes.Conteudo.MotivoId),
        decisoes.Conteudo.Texto,
        ItensDoEdital(decisoes),
        [.. documentos.Select(publicacao.Documento)]);

    private static IReadOnlyList<string> ItensDoEdital(DecisoesDoParecer decisoes) => decisoes.Conteudo.ItensDoEdital.Count > 0
        ? decisoes.Conteudo.ItensDoEdital
        : [.. decisoes.Documentos.Where(static documento => documento.Resultado == ResultadoDoItemDoParecer.NaoAceito)
            .SelectMany(static documento => documento.ItensDoEdital).Distinct(StringComparer.Ordinal)];

    /// <summary>O que a versão que a chamada segue diz dos motivos e dos documentos citados pelo parecer.</summary>
    private sealed record Publicacao(ConfiguracaoVigente Versao, IReadOnlyList<MotivoDeDecisaoDoProcesso> Motivos,
        TipoMotivoDeDecisao Tipo, LugarDaDecisao Lugar)
    {
        internal MotivoDoParecerNoResultadoDto? Motivo(Guid? motivoId)
        {
            if (motivoId is not { } citado) { return null; }

            MotivoDeDecisaoDoProcesso motivo = Motivos.Escolhido(citado, Tipo, Lugar)
                ?? throw DadoAusenteNaVersao.Erro(Versao.VersaoConfiguracaoId, "o motivo do parecer");

            return new(motivo.Codigo.Valor, motivo.Descricao);
        }

        internal DocumentoAvaliadoParaABancaDto Documento(DocumentoContestado documento) => new(
            new(documento.ExigenciaId, Versao.Configuracao.Exigencias.DocumentosExigidos
                .Single(exigencia => exigencia.Id == documento.ExigenciaId).TipoDocumentoNome),
            Pessoa(documento.Atual?.Pessoa),
            documento.Decisao is { } decisao ? CodigoComRotulo<ResultadoDoItemDoParecer>.De(decisao.Resultado) : null,
            Motivo(documento.Decisao?.MotivoId),
            documento.Decisao?.Texto,
            [.. documento.Arquivos.Select(static arquivo => new ArquivoDoItemDto(
                arquivo.Id, arquivo.Rotulo, CodigoComRotulo<FormatoPermitido>.De(arquivo.Formato), arquivo.TamanhoBytes))]);

        // O integrante da família só é identificado no recurso contra a análise documental; a pessoa candidata num grupo, sempre.
        private PessoaDoItemDto? Pessoa(PessoaDoItemDto? pessoa) => pessoa is not null
            && (ExigenciasDaBanca.MostraCpfEFamiliaNoRecurso(Tipo) || pessoa.Rotulo == DocumentosNaVersaoDaChamada.PessoaCandidata)
                ? ComCpfMascarado(pessoa)
                : null;

        private static PessoaDoItemDto ComCpfMascarado(PessoaDoItemDto pessoa) =>
            pessoa with { Cpf = pessoa.Cpf is null ? null : Cpf.Mascarar(pessoa.Cpf) };
    }
}
