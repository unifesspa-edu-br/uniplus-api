namespace Unifesspa.UniPlus.Selecao.Application.Services.Recursos.Reexame;


using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Recursos;

/// <summary>O recurso cujo reexame se pede, pela banca do ato.</summary>
internal sealed record PedidoDeReexame(Guid ProcessoSeletivoId, AtoAutorizadoDaBanca Ato, Guid RecursoId);

/// <summary>O reexame de um recurso como a pessoa o pode ver, com os documentos dele e a leitura do cadastro.</summary>
public sealed record ReexameLido
{
    internal ReexameLido(
        ReexameDoRecurso reexame, IReadOnlyList<ReexameDeDocumento> conclusoes, LeitorDosCadastros leitor, ItensDoCadastro cadastro,
        IReadOnlyList<MotivoParaDecidirDto> motivos, ArquivosDoRecurso enviados)
    {
        Enviados = enviados;
        Leitor = leitor;
        Reexame = reexame;
        Conclusoes = conclusoes;
        Documentos = reexame.Documentos(conclusoes);
        Cadastro = cadastro;
        Motivos = motivos;
    }

    public ReexameDoRecurso Reexame { get; }

    internal ArquivosDoRecurso Enviados { get; }

    public IReadOnlyList<DocumentoDoReexame> Documentos { get; }

    public IReadOnlyList<ReexameDeDocumento> Conclusoes { get; }

    internal LeitorDosCadastros Leitor { get; }

    internal ItensDoCadastro Cadastro { get; }

    internal IReadOnlyList<MotivoParaDecidirDto> Motivos { get; }

    // Só abre o documento cuja exigência a leitura do cadastro diz que a pessoa pode abrir, entregue ou não nele. O que a
    // leitura não sabe dizer, como quando não se sabe se a inscrição passa pela etapa, fica fechado.
    internal IReadOnlyCollection<Guid> ItensSemAcesso() => [.. PorItem().Keys.Except(Cadastro.ItensAbriveis())];

    /// <summary>Os documentos do reexame pelo identificador do item, o mesmo do cadastro e do parecer.</summary>
    internal Dictionary<Guid, DocumentoDoReexame> PorItem() => Documentos.ToDictionary(documento => ItemDaAnalise.IdentificadorDe(
        Reexame.Cadastro.Avaliacao.Id, documento.Documento.ExigenciaId, documento.Documento.OcorrenciaId));

    /// <summary>Os arquivos reenviados de um documento, na ordem de envio.</summary>
    internal ArquivoReenviado[] ArquivosDe(DocumentoDoReexame documento) =>
        [.. Reexame.Arquivos
            .Where(reenviado => reenviado.Documento.EDoDocumento(documento.Documento.ExigenciaId, documento.Documento.OcorrenciaId))
            .OrderBy(static reenviado => reenviado.Arquivo.ConfirmadoEm).ThenBy(static reenviado => reenviado.Arquivo.Id)];

    /// <summary>O número do arquivo, o mesmo que a pessoa vê no recurso dela.</summary>
    internal string RotuloDe(ArquivoDaApresentacao arquivo) => Enviados.RotuloDe(arquivo);

    internal bool TemPendencia => Documentos.Any(static documento =>
        documento.Situacao is SituacaoDoDocumentoNoReexame.Pendente or SituacaoDoDocumentoNoReexame.AguardandoVerificacao);
}

/// <summary>
/// Lê o reexame de um recurso para a banca. Antes do fim do prazo ele responde como inexistente. O acesso à inscrição é decidido e
/// registrado antes de ler a versão do edital, e os documentos são os da mesma leitura do cadastro, com o mesmo registro de acesso.
/// </summary>
public sealed class LeituraDoReexame(IReexamesDosRecursos reexames, QuemLeOsCadastros quemLe, AcessoAoCadastro cadastros,
    ItensDoCadastroAberto itens, ConteudoLidoPelaBanca conteudos, IDocumentosDoRecurso documentos, TimeProvider relogio)
{
    internal async Task<Result<ReexameLido>> LerAsync(PedidoDeReexame pedido, CancellationToken cancellationToken)
    {
        // A designação se confere antes de procurar o recurso: quem a perdeu não distingue o que existe do que não existe.
        Result<LeitorDosCadastros> leitor = await quemLe
            .IdentificarAsync(pedido.Ato, pedido.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);

        return leitor.IsFailure
            ? Result<ReexameLido>.Failure(leitor.Error!)
            : await DoRecursoAsync(pedido, leitor.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<ReexameLido>> DoRecursoAsync(
        PedidoDeReexame pedido, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        ReexameDoRecurso? reexame = await reexames
            .ObterAsync(pedido.Ato.Vinculos.BancaId, pedido.RecursoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (reexame is null || reexame.ProcessoSeletivoId != pedido.ProcessoSeletivoId)
        {
            return Result<ReexameLido>.Failure(ReexameDoRecursoErrors.NaoEncontrado());
        }

        DomainError? semAcesso = await cadastros.RecusaDoAcessoAInscricaoAsync(pedido.Ato, reexame.Cadastro.Encaminhamento,
            PermissaoSelecao.AvaliacoesAvaliar.Requisito, ReexameDoRecursoErrors.NaoEncontrado(), cancellationToken).ConfigureAwait(false);

        return semAcesso is null
            ? await DoCadastroAsync(leitor, reexame, cancellationToken).ConfigureAwait(false)
            : Result<ReexameLido>.Failure(semAcesso);
    }

    /// <summary>O reexame que ainda tem documento por concluir.</summary>
    internal async Task<Result<ReexameLido>> LerPendenteAsync(PedidoDeReexame pedido, CancellationToken cancellationToken)
    {
        Result<ReexameLido> lido = await LerAsync(pedido, cancellationToken).ConfigureAwait(false);

        return lido.IsSuccess && !lido.Value!.TemPendencia
            ? Result<ReexameLido>.Failure(ReexameDoRecursoErrors.JaConcluido())
            : lido;
    }

    private async Task<Result<ReexameLido>> DoCadastroAsync(
        LeitorDosCadastros leitor, ReexameDoRecurso reexame, CancellationToken cancellationToken)
    {
        Result<CadastroNaVersao> permitido = await cadastros
            .NaVersaoDaChamadaAsync(reexame.Cadastro, BancaQueAnalisaCadastros.QueDistribui, cancellationToken).ConfigureAwait(false);

        return permitido.IsSuccess
            ? await ComOsItensAsync(leitor, permitido.Value!, reexame, cancellationToken).ConfigureAwait(false)
            : Result<ReexameLido>.Failure(ReexameDoRecursoErrors.NaoEncontrado());
    }

    private async Task<Result<ReexameLido>> ComOsItensAsync(
        LeitorDosCadastros leitor, CadastroNaVersao naVersao, ReexameDoRecurso reexame, CancellationToken cancellationToken)
    {
        Result<ItensDoCadastro> doCadastro = await itens
            .ListarAsync(reexame.Cadastro.Avaliacao.Id, naVersao, leitor.Decisao, cancellationToken).ConfigureAwait(false);
        if (doCadastro.IsFailure)
        {
            return Result<ReexameLido>.Failure(doCadastro.Error!);
        }

        IReadOnlyList<MotivoParaDecidirDto> motivos = await conteudos.MotivosParaDecidirAsync(naVersao, cancellationToken).ConfigureAwait(false);
        return Result<ReexameLido>.Success(new(reexame, await ConclusoesAsync(reexame, cancellationToken).ConfigureAwait(false),
            leitor, doCadastro.Value!, motivos, await EnviadosAsync(reexame, cancellationToken).ConfigureAwait(false)));
    }

    private Task<IReadOnlyList<ReexameDeDocumento>> ConclusoesAsync(ReexameDoRecurso reexame, CancellationToken cancellationToken) =>
        reexames.ListarConclusoesAsync(
            reexame.Arquivos[0].Documento.VersaoDoRecursoId, reexame.Cadastro.Encaminhamento.BancaId, cancellationToken);

    // Os arquivos do recurso como a pessoa os vê, que é por onde cada um recebe o número dele.
    private async Task<ArquivosDoRecurso> EnviadosAsync(ReexameDoRecurso reexame, CancellationToken cancellationToken)
    {
        PreenchimentoDoRecurso preenchimento = await documentos
            .ObterPreenchimentoAsync(reexame.Cadastro.Encaminhamento.InscricaoId, reexame.PrazoDeRecursoId, cancellationToken)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException($"O recurso reexaminado não tem preenchimento no prazo {reexame.PrazoDeRecursoId}.");

        return await documentos.ListarArquivosAsync(preenchimento, cancellationToken).ConfigureAwait(false);
    }
}
