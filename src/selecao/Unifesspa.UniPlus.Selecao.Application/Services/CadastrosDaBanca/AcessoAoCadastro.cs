namespace Unifesspa.UniPlus.Selecao.Application.Services.CadastrosDaBanca;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;
using Unifesspa.UniPlus.Selecao.Application.Services.AnaliseDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.AtribuicaoDosCadastros;
using Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;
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
/// Quem pode abrir o cadastro espera o fim do período de envio.
/// </summary>
public sealed class AcessoAoCadastro(ICadastrosDaBancaReader reader, IVerificadorDeAcesso verificador,
    ConfiguracaoVigenteDoProcesso configuracoes, InicioDaAnaliseDaConvocacao inicioDaAnalise, TimeProvider relogio)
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
            ? await DepoisDoEnvioAsync(cadastro, cancellationToken).ConfigureAwait(false)
            : Result<CadastroPermitido>.Failure(semAcesso);
    }

    /// <summary>
    /// Decide e registra a permissão da operação sobre a avaliação da inscrição. A recusa é a do cadastro inexistente quando a pessoa não
    /// pode saber que ele existe; nula quando a operação é permitida.
    /// </summary>
    internal Task<DomainError?> RecusaDoAcessoAInscricaoAsync(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento,
        PermissionRequirement permissao, CancellationToken cancellationToken) =>
        RecusaAsync(permissao, Recurso(ato, encaminhamento), AvaliacaoDaConvocacaoErrors.NaoEncontrada(), cancellationToken);

    /// <summary>
    /// Decide e registra a permissão de revelar o CPF da pessoa candidata, sobre a mesma avaliação da inscrição em que a consulta se decide.
    /// A recusa é a do campo inexistente quando falta a permissão; nula quando ela foi concedida. Quem chama já conferiu o acesso ao cadastro.
    /// </summary>
    internal Task<DomainError?> RecusaDeRevelarOCpfAsync(
        AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken) =>
        RecusaAsync(PermissaoSelecao.DadosIdentificadoresRevelar.Requisito, RecursoDoCpf(ato, encaminhamento),
            ErrosDoCampoDaInscricao.NaoEncontrado, cancellationToken);

    /// <summary>
    /// Se a pessoa poderia revelar o CPF, pela mesma decisão de <see cref="RecusaDeRevelarOCpfAsync"/>; consulta de capacidade, que não
    /// registra.
    /// </summary>
    internal async Task<bool> PodeRevelarOCpfAsync(
        AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken) =>
        await verificador.PodeAsync(PermissaoSelecao.DadosIdentificadoresRevelar.Requisito, RecursoDoCpf(ato, encaminhamento), cancellationToken)
            .ConfigureAwait(false) == ResultadoDoAcesso.Permitido;

    private async Task<DomainError?> RecusaAsync(
        PermissionRequirement permissao, ResourceContext recurso, DomainError naoEncontrado, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso acesso = await verificador.ExigirAsync(permissao, recurso, cancellationToken).ConfigureAwait(false);
        return acesso == ResultadoDoAcesso.Permitido ? null : AcessoAoProcesso.RecusaOuNaoEncontrado(acesso, naoEncontrado);
    }

    private async Task<Result<CadastroPermitido>> DepoisDoEnvioAsync(CadastroRecebido cadastro, CancellationToken cancellationToken)
    {
        Result<CadastroPermitido> permitido = await NaVersaoDaChamadaAsync(cadastro, cancellationToken).ConfigureAwait(false);
        if (permitido.IsFailure)
        {
            return permitido;
        }

        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        Result<InicioDaAnalise> inicio = await inicioDaAnalise.LerDaChamadaAsync(
            encaminhamento.ProcessoSeletivoId, encaminhamento.ChamadaId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        DomainError? recusa = inicio.IsFailure ? inicio.Error : inicio.Value!.Recusa();
        return recusa is null ? permitido : Result<CadastroPermitido>.Failure(recusa);
    }

    private static ResourceContext Recurso(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) => AcessoAoProcesso.AvaliacaoDaInscricao(
        ato.Fase, encaminhamento.ProcessoSeletivoId, ato.Vinculos.EtapaId!.Value, encaminhamento.BancaId, encaminhamento.InscricaoId).Value!;

    private static ResourceContext RecursoDoCpf(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) =>
        Recurso(ato, encaminhamento).ComCampo(ConjuntoBasicoDaInscricao.Cpf, ocorrencia: null).Value!;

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
