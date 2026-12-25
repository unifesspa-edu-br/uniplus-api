namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Commands.AnaliseDosCadastros;

using Domain.Entities;
using Domain.Errors;
using Domain.Interfaces;

using Kernel.Results;

using Permissoes;

using Services.AcessoPelaBanca;
using Services.CadastrosDaBanca;

/// <summary>A leitura feita antes dos bloqueios: a convocação do cadastro, os documentos de que sai a versão dele e os envios que havia.</summary>
internal sealed record CadastroLidoParaADevolucao(
    EncaminhamentoDaConvocacao Encaminhamento, DocumentosRelidos Documentos, EnviosVistos Envios);

/// <summary>
/// Lê, para quem conduz a banca, o que a versão do cadastro precisa. Os documentos são lidos como a consulta os lê, para que o
/// <c>ETag</c> seja o mesmo, e nada deles sai na resposta: o documento que quem conduz não pode abrir não impede a devolução.
/// </summary>
public sealed class LeituraDoCadastroParaADevolucao(QuemLeOsCadastros quemLe, ICadastrosDaBancaReader reader,
    AcessoAoCadastro acessoAoCadastro, ItensDoCadastroAberto documentos, ItensDeConferenciaDoCadastro conferencia,
    EnviosDaInscricao envios)
{
    internal async Task<Result<CadastroLidoParaADevolucao>> LerAsync(DevolverCadastroCommand command, CancellationToken cancellationToken)
    {
        Result<LeitorDosCadastros> leitor = await quemLe
            .IdentificarAsync(command.AtoAutorizado, command.ProcessoSeletivoId, cancellationToken).ConfigureAwait(false);
        if (leitor.IsFailure)
        {
            return Result<CadastroLidoParaADevolucao>.ValidationFailure(leitor.Errors);
        }

        // Quem deixou de conduzir depois de a rota decidir o acesso não lê nada.
        return leitor.Value!.Conduz
            ? await LerDoCadastroAsync(command, leitor.Value!, cancellationToken).ConfigureAwait(false)
            : Result<CadastroLidoParaADevolucao>.Failure(AtoAutorizadoDaBanca.DesignacaoMudou);
    }

    private async Task<Result<CadastroLidoParaADevolucao>> LerDoCadastroAsync(
        DevolverCadastroCommand command, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        CadastroRecebido? cadastro = await reader
            .ObterAsync(leitor.Visiveis, command.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        return cadastro is null
            ? Result<CadastroLidoParaADevolucao>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada())
            : await LerComAcessoAsync(command.AtoAutorizado, leitor, cadastro, cancellationToken).ConfigureAwait(false);
    }

    // O acesso à inscrição, com a permissão de conduzir, se decide e registra antes de ler o que o cadastro traz.
    private async Task<Result<CadastroLidoParaADevolucao>> LerComAcessoAsync(
        AtoAutorizadoDaBanca ato, LeitorDosCadastros leitor, CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        DomainError? semAcesso = await acessoAoCadastro.RecusaDoAcessoAInscricaoAsync(
            ato, cadastro.Encaminhamento, PermissaoSelecao.AvaliacoesConduzir.Requisito, cancellationToken).ConfigureAwait(false);
        if (semAcesso is not null)
        {
            return Result<CadastroLidoParaADevolucao>.Failure(semAcesso);
        }

        Result<CadastroNaVersao> permitido = await acessoAoCadastro
            .NaVersaoDaChamadaAsync(cadastro, BancaQueAnalisaCadastros.QueAnalisa, cancellationToken).ConfigureAwait(false);
        return permitido.IsFailure
            ? Result<CadastroLidoParaADevolucao>.ValidationFailure(permitido.Errors)
            : await LerComOsEnviosAsync(leitor, cadastro.Avaliacao.Id, permitido.Value!, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<CadastroLidoParaADevolucao>> LerComOsEnviosAsync(LeitorDosCadastros leitor,
        Guid avaliacaoId, CadastroNaVersao cadastro, CancellationToken cancellationToken)
    {
        Guid inscricaoId = cadastro.Encaminhamento.InscricaoId;
        // Contados antes da leitura: um envio durante ela também aparece como mudança.
        EnviosVistos vistos = await envios.LerAsync(inscricaoId, cancellationToken).ConfigureAwait(false);
        Result<ItensDoCadastro> lidos = await documentos
            .ListarAsync(avaliacaoId, cadastro, leitor.Decisao, cancellationToken).ConfigureAwait(false);
        return lidos.IsFailure
            ? Result<CadastroLidoParaADevolucao>.Failure(lidos.Error!)
            : Result<CadastroLidoParaADevolucao>.Success(new(cadastro.Encaminhamento,
                await DocumentosDeAsync(cadastro, lidos.Value!, cancellationToken).ConfigureAwait(false), vistos));
    }

    // A escolha da lista forma a versão do cadastro, como na consulta que o abre.
    private async Task<DocumentosRelidos> DocumentosDeAsync(
        CadastroNaVersao cadastro, ItensDoCadastro itens, CancellationToken cancellationToken) =>
        new(itens.Analise, itens.Lido.ComprovantesDaRevisao,
            (await conferencia.EscolhaEmVigorAsync(cadastro, cancellationToken).ConfigureAwait(false))?.Id, itens.EnviadoEm is not null);
}
