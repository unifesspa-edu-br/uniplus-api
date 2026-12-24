namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;

/// <summary>Um cadastro que quem consulta pode abrir.</summary>
/// <param name="Recebido">O cadastro, com a convocação que a banca recebeu.</param>
/// <param name="NaVersao">A banca na versão da configuração que a chamada segue.</param>
internal sealed record CadastroPermitido(CadastroRecebido Recebido, CadastroNaVersao NaVersao);

/// <summary>
/// Decide se a pessoa pode abrir um cadastro, para quem mostra o conteúdo dele ou abre um arquivo. O que não existe, o de outra banca e o
/// que a pessoa não pode abrir têm a mesma recusa. A consulta da avaliação da inscrição é decidida e registrada antes de ler a versão.
/// </summary>
public sealed class AcessoAoCadastro(
    ICadastrosDaBancaReader reader, IVerificadorDeAcesso verificador, ConfiguracaoVigenteDoProcesso configuracoes)
{
    internal async Task<Result<CadastroPermitido>> ExigirAsync(
        AtoAutorizadoDaBanca ato, Guid avaliacaoId, LeitorDosCadastros leitor, CancellationToken cancellationToken)
    {
        CadastroRecebido? cadastro = await reader.ObterAsync(leitor.Visiveis, avaliacaoId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null || !leitor.PodeAbrir(cadastro.Avaliacao))
        {
            return Result<CadastroPermitido>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        }

        DomainError? semAcesso = await RecusaDoAcessoAInscricaoAsync(ato, cadastro.Encaminhamento,
            PermissaoSelecao.AvaliacoesConsultar.Requisito, cancellationToken).ConfigureAwait(false);
        return semAcesso is null
            ? await NaVersaoDaChamadaAsync(cadastro, cancellationToken).ConfigureAwait(false)
            : Result<CadastroPermitido>.Failure(semAcesso);
    }

    /// <summary>
    /// Decide e registra a permissão da operação sobre a avaliação da inscrição. A recusa é a do cadastro inexistente quando a pessoa não
    /// pode saber que ele existe; nula quando a operação é permitida.
    /// </summary>
    internal async Task<DomainError?> RecusaDoAcessoAInscricaoAsync(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento,
        PermissionRequirement permissao, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await verificador
            .ExigirAsync(permissao, Recurso(ato, encaminhamento), cancellationToken).ConfigureAwait(false);
        return acesso == ResultadoDoAcesso.Permitido
            ? null
            : AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }

    private static ResourceContext Recurso(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) => AcessoAoProcesso.AvaliacaoDaInscricao(
        ato.Fase, encaminhamento.ProcessoSeletivoId, ato.Vinculos.EtapaId!.Value, encaminhamento.BancaId, encaminhamento.InscricaoId).Value!;

    /// <summary>
    /// A banca na versão que a chamada segue; a que nela não distribui cadastros não tem este cadastro. Quem chama já conferiu o acesso.
    /// </summary>
    internal async Task<Result<CadastroPermitido>> NaVersaoDaChamadaAsync(CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        ConfiguracaoVigente versao = (await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(configuracoes, encaminhamento.ProcessoSeletivoId,
            [encaminhamento.VersaoConfiguracaoId], cancellationToken).ConfigureAwait(false))[encaminhamento.VersaoConfiguracaoId];
        return BancaQueAnalisaCadastros.QueDistribui(versao.Configuracao, encaminhamento.BancaId) is { } banca
            ? Result<CadastroPermitido>.Success(new(cadastro, new(versao, banca, encaminhamento)))
            : Result<CadastroPermitido>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }
}
