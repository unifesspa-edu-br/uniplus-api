namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos.Julgamento;

internal sealed record ConteudoReunido(IReadOnlyList<RecursoReunido> Recursos, ReexamesDasVersoes Reexames,
    IReadOnlyList<DocumentoDoReexame> Documentos)
{
    public override string ToString() => nameof(ConteudoReunido);
}

/// <summary>Confere os reexames dos recursos e prepara suas conclusões para quem julga.</summary>
public sealed class ReexamesDoConteudoDaBanca(RecursosReunidosNoJulgamento reunidos, ILeituraNoMesmoInstante instante,
    IReexamesDosRecursos reexames, AcessoAoCadastro cadastros, ConteudoLidoPelaBanca conteudos, ICifradorDoParecer cifrador)
{
    private readonly Dictionary<Guid, CadastroRecebido> _cadastrosPorItem = [];
    private readonly Dictionary<(Guid ChamadaId, Guid BancaId), IReadOnlyList<MotivoParaDecidirDto>> _motivosPorChamadaEBanca = [];

    internal Task<Result<ConteudoReunido>> LerAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken) =>
        instante.LerAsync(ct => NoMesmoInstanteAsync(julgamento, ct), cancellationToken);

    private async Task<Result<ConteudoReunido>> NoMesmoInstanteAsync(JulgamentoDeRecurso julgamento, CancellationToken cancellationToken)
    {
        Result<IReadOnlyList<RecursoReunido>> lidos = await reunidos.ListarAsync(julgamento, cancellationToken).ConfigureAwait(false);
        if (lidos.IsFailure) { return Result<ConteudoReunido>.Failure(lidos.Error!); }
        ReexamesDasVersoes dosRecursos = await reexames.ListarDasVersoesAsync(
            [.. lidos.Value!.Select(static recurso => recurso.Versao.Id)], cancellationToken).ConfigureAwait(false);
        IReadOnlyList<DocumentoDoReexame> documentos = DocumentoDoReexame.Agrupar(dosRecursos.Arquivos, dosRecursos.Conclusoes);
        return documentos.Any(static documento => documento.PorConcluir)
            ? Result<ConteudoReunido>.Failure(JulgamentoDeRecursoErrors.JulgamentoNaoEncontrado())
            : Result<ConteudoReunido>.Success(new(lidos.Value!, dosRecursos, documentos));
    }

    internal async Task<Result<IReadOnlyList<ReexameDoDocumentoParaABancaDto>?>> DoArquivoAsync(
        ConteudoReunido lido, Guid arquivoId, bool permite, CancellationToken cancellationToken)
    {
        ArquivoReenviado[] origens = [.. lido.Reexames.Arquivos.Where(arquivo => arquivo.Arquivo.Id == arquivoId)
            .OrderBy(static arquivo => arquivo.Documento.BancaId)];
        if (origens.Length == 0) { return Result<IReadOnlyList<ReexameDoDocumentoParaABancaDto>?>.Success(null); }
        List<ReexameDoDocumentoParaABancaDto> saida = [];
        foreach (ArquivoReenviado origem in origens)
        {
            Result<ReexameDoDocumentoParaABancaDto> item = await DoDocumentoAsync(lido, origem.Documento, permite, cancellationToken)
                .ConfigureAwait(false);
            if (item.IsFailure) { return Result<IReadOnlyList<ReexameDoDocumentoParaABancaDto>?>.Failure(item.Error!); }
            saida.Add(item.Value!);
        }
        return Result<IReadOnlyList<ReexameDoDocumentoParaABancaDto>?>.Success(saida);
    }

    private async Task<Result<ReexameDoDocumentoParaABancaDto>> DoDocumentoAsync(
        ConteudoReunido lido, DocumentoReenviadoNoRecurso origem, bool permite, CancellationToken cancellationToken)
    {
        DocumentoDoReexame documento = lido.Documentos.Single(item => MesmaChave(origem, item.Documento));
        ReexameDeDocumento? conclusao = lido.Reexames.Conclusoes.SingleOrDefault(item => MesmaChave(origem, item));
        if (!permite || conclusao is null)
        {
            return Result<ReexameDoDocumentoParaABancaDto>.Success(new(CodigoComRotulo<SituacaoDoDocumentoNoReexame>.De(documento.Situacao), null));
        }
        Result<ConclusaoDoDocumentoDto> conteudo = await ConclusaoAsync(origem, conclusao, cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<ReexameDoDocumentoParaABancaDto>.Failure(conteudo.Error!)
            : Result<ReexameDoDocumentoParaABancaDto>.Success(new(CodigoComRotulo<SituacaoDoDocumentoNoReexame>.De(documento.Situacao), conteudo.Value));
    }

    private async Task<Result<ConclusaoDoDocumentoDto>> ConclusaoAsync(
        DocumentoReenviadoNoRecurso origem, ReexameDeDocumento conclusao, CancellationToken cancellationToken)
    {
        ConteudoDoItemDoParecer conteudo = await cifrador.DecifrarItemAsync(conclusao.Id, conclusao.Conteudo, cancellationToken)
            .ConfigureAwait(false);
        Result<MotivoCitadoDto?> motivo = await MotivoAsync(origem.ItemDoParecerId, conteudo.MotivoId, cancellationToken).ConfigureAwait(false);
        return motivo.IsFailure ? Result<ConclusaoDoDocumentoDto>.Failure(motivo.Error!)
            : Result<ConclusaoDoDocumentoDto>.Success(new(conteudo.Resultado.Codigo(), motivo.Value, conteudo.Texto, conteudo.ItensDoEdital)
            { DataDeEmissao = conteudo.DataDeEmissao, DataDeVencimento = conteudo.DataDeVencimento });
    }

    private async Task<Result<MotivoCitadoDto?>> MotivoAsync(Guid itemId, Guid? motivoId, CancellationToken cancellationToken)
    {
        if (motivoId is null) { return Result<MotivoCitadoDto?>.Success(null); }
        CadastroRecebido cadastro = await CadastroDaRecusaAsync(itemId, cancellationToken).ConfigureAwait(false);
        Result<IReadOnlyList<MotivoParaDecidirDto>> motivos = await MotivosAsync(cadastro, cancellationToken).ConfigureAwait(false);
        if (motivos.IsFailure) { return Result<MotivoCitadoDto?>.Failure(motivos.Error!); }
        MotivoParaDecidirDto? motivo = motivos.Value!.FirstOrDefault(item => item.MotivoDeDecisaoId == motivoId);
        return Result<MotivoCitadoDto?>.Success(motivo is null ? null : new(motivo.MotivoDeDecisaoId, motivo.Codigo, motivo.Descricao));
    }

    private async Task<CadastroRecebido> CadastroDaRecusaAsync(Guid itemId, CancellationToken cancellationToken)
    {
        if (_cadastrosPorItem.TryGetValue(itemId, out CadastroRecebido? cadastro)) { return cadastro; }
        cadastro = await reexames.ObterCadastroDaRecusaAsync(itemId, cancellationToken).ConfigureAwait(false);
        _cadastrosPorItem.Add(itemId, cadastro);
        return cadastro;
    }

    private async Task<Result<IReadOnlyList<MotivoParaDecidirDto>>> MotivosAsync(
        CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        (Guid ChamadaId, Guid BancaId) chave = (cadastro.Encaminhamento.ChamadaId, cadastro.Encaminhamento.BancaId);
        if (_motivosPorChamadaEBanca.TryGetValue(chave, out IReadOnlyList<MotivoParaDecidirDto>? lidos))
        { return Result<IReadOnlyList<MotivoParaDecidirDto>>.Success(lidos); }
        Result<CadastroNaVersao> versao = await cadastros.NaVersaoDaChamadaAsync(
            cadastro, BancaQueAnalisaCadastros.QueDistribui, cancellationToken).ConfigureAwait(false);
        if (versao.IsFailure) { return Result<IReadOnlyList<MotivoParaDecidirDto>>.Failure(versao.Error!); }
        IReadOnlyList<MotivoParaDecidirDto> motivos = await conteudos.MotivosParaDecidirAsync(versao.Value!, cancellationToken).ConfigureAwait(false);
        _motivosPorChamadaEBanca.Add(chave, motivos);
        return Result<IReadOnlyList<MotivoParaDecidirDto>>.Success(motivos);
    }

    private static bool MesmaChave(DocumentoReenviadoNoRecurso origem, DocumentoReenviadoNoRecurso outro) =>
        origem.VersaoDoRecursoId == outro.VersaoDoRecursoId && origem.ExigenciaId == outro.ExigenciaId
        && origem.OcorrenciaId == outro.OcorrenciaId && origem.BancaId == outro.BancaId;

    private static bool MesmaChave(DocumentoReenviadoNoRecurso origem, ReexameDeDocumento outro) =>
        origem.VersaoDoRecursoId == outro.VersaoDoRecursoId && origem.ExigenciaId == outro.ExigenciaId
        && origem.OcorrenciaId == outro.OcorrenciaId && origem.BancaId == outro.BancaId;
}
