namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Commands.AnaliseDosCadastros;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;
using Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Kernel.Results;

using Permissoes;

using Services.AcessoPelaBanca;
using Services.AtribuicaoDosCadastros;
using Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;

/// <summary>O que o parecer precisa dos documentos do cadastro.</summary>
internal sealed record DocumentosDoParecer(ItensDaAnalise Itens, IReadOnlyCollection<Guid> ItensSemAcesso,
    IReadOnlyCollection<ArquivosDoItem> Arquivos, IReadOnlyCollection<Guid> ComprovantesDaRevisao, ConteudoDoCadastro Conteudo);

/// <summary>Os envios que a inscrição tinha quando os documentos foram lidos.</summary>
internal sealed record EnviosVistos(Guid InscricaoId, int Quantos);

/// <summary>A leitura feita antes das travas; sem documentos quando o cadastro não estava com quem registra.</summary>
internal sealed record CadastroLidoAntesDasTravas(
    AvaliacaoDaConvocacao Avaliacao, EncaminhamentoDaConvocacao Encaminhamento, DocumentosDoParecer? Documentos, EnviosVistos? Envios);

public sealed class LeituraDoCadastroParaOParecer(QuemLeOsCadastros quemLe, ICadastrosDaBancaReader reader,
    IVerificadorDeAcesso verificador, AcessoAoCadastro acessoAoCadastro, ConteudoLidoPelaBanca conteudos,
    EnviosDaInscricao envios)
{
    internal async Task<Result<CadastroLidoAntesDasTravas>> LerAsync(RegistrarParecerDaBancaCommand command, CancellationToken cancellationToken)
    {
        Result<LeitorDosCadastros> leitor = await quemLe
            .IdentificarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (leitor.IsFailure)
        {
            return Result<CadastroLidoAntesDasTravas>.ValidationFailure(leitor.Errors);
        }

        // Todos os da banca: o cadastro que está com outra pessoa se recusa como tal, e não como inexistente.
        CadastroRecebido? cadastro = await reader
            .ObterAsync(leitor.Value!.Visiveis with { Todos = true }, command.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        return cadastro is null
            ? Result<CadastroLidoAntesDasTravas>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await LerDoCadastroAsync(command.AtoAutorizado, leitor.Value!, cadastro, cancellationToken).ConfigureAwait(false);
    }

    // O acesso à inscrição se confere antes de qualquer resposta sobre o cadastro: sem ele, a recusa é a do cadastro inexistente.
    private async Task<Result<CadastroLidoAntesDasTravas>> LerDoCadastroAsync(
        AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor, CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await verificador.ExigirAsync(PermissaoSelecao.AvaliacoesAvaliar.Requisito,
            AcessoAoCadastro.Recurso(ato, cadastro.Encaminhamento), cancellationToken).ConfigureAwait(false);
        if (acesso != ResultadoDoAcesso.Permitido)
        {
            return Result<CadastroLidoAntesDasTravas>.Failure(
                AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AvaliacaoDaConvocacaoErrors.NaoEncontrada()));
        }

        return leitor.EstaCom(cadastro.Avaliacao)
            ? await LerNaVersaoDaChamadaAsync(leitor, cadastro, cancellationToken).ConfigureAwait(false)
            : Result<CadastroLidoAntesDasTravas>.Success(new(cadastro.Avaliacao, cadastro.Encaminhamento, null, null));
    }

    private async Task<Result<CadastroLidoAntesDasTravas>> LerNaVersaoDaChamadaAsync(
        LeitorDosCadastros leitor, CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> permitido = await acessoAoCadastro.NaVersaoDaChamadaAsync(cadastro, cancellationToken).ConfigureAwait(false);
        return permitido.IsFailure
            ? Result<CadastroLidoAntesDasTravas>.ValidationFailure(permitido.Errors)
            : await LerComOsEnviosAsync(leitor, cadastro.Avaliacao, permitido.Value!.NaVersao, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroLidoAntesDasTravas>> LerComOsEnviosAsync(LeitorDosCadastros leitor,
        AvaliacaoDaConvocacao avaliacao, CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        // Contados antes da leitura: um envio durante ela também aparece como mudança.
        EnviosVistos vistos = new(encaminhamento.InscricaoId,
            await envios.ContarAsync(encaminhamento.InscricaoId, cancellationToken).ConfigureAwait(false));
        Result<DocumentosDoParecer> lidos = await LerDocumentosAsync(leitor, avaliacao.Id, cadastro, cancellationToken)
            .ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<CadastroLidoAntesDasTravas>.ValidationFailure(lidos.Errors)
            : Result<CadastroLidoAntesDasTravas>.Success(new(avaliacao, encaminhamento, lidos.Value!, vistos));
    }

    // Os documentos e os comprovantes são os da mesma leitura que a consulta do cadastro mostra, e dão o mesmo ETag.
    private async Task<Result<DocumentosDoParecer>> LerDocumentosAsync(LeitorDosCadastros leitor,
        Guid avaliacaoId, CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        Result<ConteudoDoCadastro> conteudo = await conteudos.LerAsync(avaliacaoId, cadastro, leitor, cancellationToken).ConfigureAwait(false);
        return conteudo.IsFailure
            ? Result<DocumentosDoParecer>.ValidationFailure(conteudo.Errors)
            : Result<DocumentosDoParecer>.Success(DoParecer(conteudo.Value!));
    }

    private static DocumentosDoParecer DoParecer(ConteudoDoCadastro conteudo)
    {
        ItensDoCadastro itens = conteudo.Documentos;
        // O formulário que nunca foi enviado não tem comprovante: o item guarda o envio mais recente que foi considerado.
        Guid ultimoEnvio = itens.Lido.ComprovantesVigentes.DefaultIfEmpty().Max();
        return new(itens.Analise,
            itens.ItensSemAcesso(),
            [.. itens.Lido.Documentos.Select(documento => new ArquivosDoItem(itens.ItemDe(documento),
                documento.Comprovante?.Id ?? ultimoEnvio, [.. documento.Arquivos.Select(static arquivo => arquivo.HashSha256)]))],
            itens.Lido.ComprovantesDaRevisao, conteudo);
    }
}
