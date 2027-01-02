namespace Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;

using Commands.AnaliseDosCadastros;

using Domain.Entities;
using Domain.Interfaces;

using Kernel.Results;

using Services.CadastrosDaBanca;

/// <summary>A leitura feita antes dos bloqueios: a convocação do cadastro, os documentos de que sai a versão dele e os envios que havia.</summary>
internal sealed record CadastroLidoParaADevolucao(
    EncaminhamentoDaConvocacao Encaminhamento, DocumentosRelidos Documentos, EnviosVistos Envios);

/// <summary>
/// Lê, para quem conduz a banca, o que a versão do cadastro precisa. Os documentos são lidos como a consulta os lê, para que o
/// <c>ETag</c> seja o mesmo, e nada deles sai na resposta: o documento que quem conduz não pode abrir não impede a devolução.
/// </summary>
public sealed class LeituraDoCadastroParaADevolucao(LeituraDoCadastroDeQuemConduz cadastros, ItensDoCadastroAberto documentos,
    ItensDeConferenciaDoCadastro conferencia, EnviosDaInscricao envios)
{
    internal async Task<Result<CadastroLidoParaADevolucao>> LerAsync(DevolverCadastroCommand command, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> cadastro = await cadastros
            .LerAsync(command.AtoAutorizado, command.ProcessoSeletivoId, command.AvaliacaoId, cancellationToken).ConfigureAwait(false);
        return cadastro.IsFailure
            ? Result<CadastroLidoParaADevolucao>.ValidationFailure(cadastro.Errors)
            : await LerComOsEnviosAsync(cadastro.Value!.Leitor, cadastro.Value.Recebido.Avaliacao.Id, cadastro.Value.NaVersao,
                cancellationToken).ConfigureAwait(false);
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
