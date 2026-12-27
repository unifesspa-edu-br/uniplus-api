namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>O cadastro que a decisão contestada avaliou, na versão que a chamada segue.</summary>
/// <param name="Versao">A versão da configuração que a chamada segue, com os motivos que o edital deu à banca.</param>
/// <param name="Cadastro">Os documentos do cadastro, com o que a banca do recurso pode abrir.</param>
internal sealed record CadastroContestado(ConfiguracaoVigente Versao, ItensDoCadastro Cadastro);

/// <summary>
/// Lê, com a permissão de julgar o recurso, o cadastro que a decisão contestada avaliou. O acesso a ele é registrado antes de qualquer
/// resposta ou documento ser lido.
/// </summary>
public sealed class LeituraDoCadastroContestado(
    IEncaminhamentosDaConvocacaoRepository encaminhamentos, ConfiguracaoVigenteDoProcesso configuracoes, ItensDoCadastroAberto itens,
    IComprovanteDaInscricaoRepository comprovantes, IDocumentoDaInscricaoRepository arquivos)
{
    /// <summary>
    /// O que o parecer viu e o cadastro pode já não ter. Só se lê depois de <see cref="LerAsync"/>, que registra o acesso; do
    /// comprovante vêm só os documentos, sem as respostas.
    /// </summary>
    internal async Task<EvidenciaDaDecisao> LerEvidenciaAsync(
        Guid inscricaoId, ParecerDaBanca parecer, ConfiguracaoVigente versao, CancellationToken cancellationToken)
    {
        Guid[] citados = [.. parecer.Itens.Select(static item => item.ComprovanteId).Concat(parecer.ComprovantesConferidos).Distinct()];
        IReadOnlyList<DocumentosDoComprovanteEmitido> emitidos = await comprovantes
            .ListarDocumentosAsync(inscricaoId, citados, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<ArquivoDaApresentacao> guardados = await arquivos
            .ListarArquivosDaInscricaoAsync(inscricaoId, cancellationToken).ConfigureAwait(false);

        return new(emitidos, guardados, versao.Configuracao.Exigencias.DocumentosExigidos);
    }

    /// <summary>Quem chama já abriu o recurso contra o resultado de uma chamada.</summary>
    internal async Task<Result<CadastroContestado>> LerAsync(
        RecursoAbertoPelaBanca aberto, AvaliacaoComParecerPublicado avaliacao, CancellationToken cancellationToken)
    {
        JulgamentoDeRecurso julgamento = aberto.Julgamento;
        IReadOnlyList<EncaminhamentoDaConvocacao> daChamada = await encaminhamentos
            .ListarDaInscricaoNaChamadaAsync(julgamento.InscricaoId, julgamento.ChamadaId!.Value, cancellationToken).ConfigureAwait(false);
        EncaminhamentoDaConvocacao encaminhamento = daChamada.Single(item => item.BancaId == avaliacao.BancaId);
        Result<ConfiguracaoVigente> versao = await configuracoes.LerDaVersaoAsync(
            julgamento.ProcessoSeletivoId, encaminhamento.VersaoConfiguracaoId, cancellationToken).ConfigureAwait(false);
        if (versao.IsFailure) { return Result<CadastroContestado>.Failure(versao.Error!); }

        Result<ItensDoCadastro> cadastro = await itens.ListarAsync(avaliacao.AvaliacaoId,
            NaVersao(versao.Value!, encaminhamento), aberto.Decisao, cancellationToken).ConfigureAwait(false);

        return cadastro.IsFailure
            ? Result<CadastroContestado>.Failure(cadastro.Error!)
            : Result<CadastroContestado>.Success(new(versao.Value!, cadastro.Value!));
    }

    private static CadastroNaVersao NaVersao(ConfiguracaoVigente versao, EncaminhamentoDaConvocacao encaminhamento) => new(versao,
        BancaQueAnalisaCadastros.QueAnalisa(versao.Configuracao, encaminhamento.BancaId)
            ?? throw new InvalidOperationException($"A banca {encaminhamento.BancaId} não analisa cadastros na versão que a chamada segue."),
        encaminhamento);
}
