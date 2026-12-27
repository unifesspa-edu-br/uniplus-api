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
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Um cadastro que quem consulta pode abrir.</summary>
/// <param name="Leitor">Quem consulta.</param>
/// <param name="Recebido">O cadastro, com a convocação que a banca recebeu.</param>
/// <param name="NaVersao">A banca na versão da configuração que a chamada segue.</param>
internal sealed record CadastroPermitido(LeitorDosCadastros Leitor, CadastroRecebido Recebido, CadastroNaVersao NaVersao);

/// <summary>
/// Diz quem lê os cadastros da banca: o que a lista e o resumo precisam saber de quem consulta e se a pessoa abre um cadastro, para quem
/// mostra o conteúdo dele ou abre um arquivo. Na banca de ato individual, a pessoa abre o que está com ela, e quem conduz abre todos; na
/// que decide por votação, todos os que a compõem abrem todos. O modo é o da versão que a chamada segue. Quem pode abrir o cadastro na
/// banca que decide espera o fim do período de envio.
/// </summary>
public sealed class AcessoAoCadastro(QuemLeOsCadastros quemLe, ICadastrosDaBancaReader reader, IVerificadorDeAcesso verificador,
    ConfiguracaoVigenteDoProcesso configuracoes, InicioDaAnaliseDaConvocacao inicioDaAnalise, TimeProvider relogio)
{
    /// <summary>Quem consulta a lista, o resumo e a busca, com as versões em que a banca vota, de que dependem a situação e o filtro por situação.</summary>
    internal async Task<Result<LeitorDosCadastros>> IdentificarLeitorAsync(
        AtoAutorizadoDaBanca ato, Guid processoId, CancellationToken cancellationToken)
    {
        Result<LeitorDosCadastros> leitor = await quemLe.IdentificarAsync(ato, processoId, cancellationToken).ConfigureAwait(false);
        return leitor.IsFailure
            ? leitor
            : Result<LeitorDosCadastros>.Success(leitor.Value! with
            {
                VersoesComVotacao = await VersoesComVotacaoAsync(leitor.Value!.BancaId, processoId, cancellationToken).ConfigureAwait(false),
            });
    }

    /// <summary>
    /// O cadastro, para quem pode abri-lo. O que não existe, o de outra banca e o que a pessoa não pode abrir têm a mesma recusa. A versão
    /// que a chamada segue é lida antes do registro do acesso, porque é ela que diz o modo de decidir, e a configuração não é dado da
    /// pessoa. A consulta da avaliação da inscrição é decidida e registrada antes de o conteúdo do cadastro ser lido.
    /// </summary>
    internal Task<Result<CadastroPermitido>> ExigirAsync(
        AtoAutorizadoDaBanca ato, Guid processoId, Guid avaliacaoId, CancellationToken cancellationToken) =>
        ExigirSeAtenderAsync(ato, processoId, avaliacaoId, PermissaoSelecao.AvaliacoesConsultar.Requisito,
            static _ => true, cancellationToken);

    /// <summary>
    /// Como <see cref="ExigirAsync"/>, com a permissão informada e só para o cadastro que a banca decide por votação: o de banca que não
    /// vota responde como o que não existe, sem registro de acesso à inscrição.
    /// </summary>
    internal Task<Result<CadastroPermitido>> ExigirEmVotacaoAsync(AtoAutorizadoDaBanca ato, Guid processoId, Guid avaliacaoId,
        PermissionRequirement permissao, CancellationToken cancellationToken) =>
        ExigirSeAtenderAsync(ato, processoId, avaliacaoId, permissao,
            static cadastro => cadastro.Leitor.DecidePorVotacao(cadastro.Recebido.Encaminhamento), cancellationToken);

    private async Task<Result<CadastroPermitido>> ExigirSeAtenderAsync(AtoAutorizadoDaBanca ato, Guid processoId, Guid avaliacaoId,
        PermissionRequirement permissao, Predicate<CadastroPermitido> atende, CancellationToken cancellationToken)
    {
        Result<LeitorDosCadastros> leitor = await quemLe.IdentificarAsync(ato, processoId, cancellationToken).ConfigureAwait(false);
        if (leitor.IsFailure) return Result<CadastroPermitido>.Failure(leitor.Error!);

        CadastroPermitido? cadastro = await QueAbreAsync(leitor.Value!, avaliacaoId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null || !atende(cadastro))
        {
            return Result<CadastroPermitido>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
        }

        DomainError? semAcesso = await RecusaDoAcessoAInscricaoAsync(
            ato, cadastro.Recebido.Encaminhamento, permissao, cancellationToken).ConfigureAwait(false);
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
        RecusaDoAcessoAInscricaoAsync(ato, encaminhamento, permissao, AvaliacaoDaConvocacaoErrors.NaoEncontrada(), cancellationToken);

    /// <summary>Como <see cref="RecusaDoAcessoAInscricaoAsync(AtoAutorizadoDaBanca, EncaminhamentoDaConvocacao, PermissionRequirement, CancellationToken)"/>, para o que se pede sobre o cadastro e tem a sua própria recusa de inexistente.</summary>
    internal Task<DomainError?> RecusaDoAcessoAInscricaoAsync(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento,
        PermissionRequirement permissao, DomainError naoEncontrado, CancellationToken cancellationToken) =>
        RecusaAsync(permissao, Recurso(ato, encaminhamento), naoEncontrado, cancellationToken);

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

    private async Task<Result<CadastroPermitido>> DepoisDoEnvioAsync(CadastroPermitido cadastro, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Recebido.Encaminhamento;
        Result<InicioDaAnalise> inicio = await inicioDaAnalise.LerDaChamadaAsync(
            encaminhamento.ProcessoSeletivoId, encaminhamento.ChamadaId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        DomainError? recusa = inicio.IsFailure ? inicio.Error : inicio.Value!.RecusaPara(cadastro.NaVersao.Banca);
        return recusa is null ? Result<CadastroPermitido>.Success(cadastro) : Result<CadastroPermitido>.Failure(recusa);
    }

    private static ResourceContext Recurso(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) => AcessoAoProcesso.AvaliacaoDaInscricao(
        ato.Fase, encaminhamento.ProcessoSeletivoId, ato.Vinculos.EtapaId!.Value, encaminhamento.BancaId, encaminhamento.InscricaoId).Value!;

    private static ResourceContext RecursoDoCpf(AtoAutorizadoDaBanca ato, EncaminhamentoDaConvocacao encaminhamento) =>
        Recurso(ato, encaminhamento).ComCampo(ConjuntoBasicoDaInscricao.Cpf, ocorrencia: null).Value!;

    /// <summary>
    /// A banca na versão que a chamada segue, para quem registra o parecer ou devolve o cadastro: a que nela não serve ao ato não
    /// tem este cadastro. Quem chama já conferiu o acesso.
    /// </summary>
    /// <param name="cadastro">O cadastro, com a convocação que a banca recebeu.</param>
    /// <param name="queServe">
    /// Procura a banca na configuração: o parecer de ato individual exige a que distribui cadastros; a devolução, a que os analisa.
    /// </param>
    /// <param name="cancellationToken">Cancelamento.</param>
    internal async Task<Result<CadastroNaVersao>> NaVersaoDaChamadaAsync(CadastroRecebido cadastro,
        BancaDoCadastro queServe, CancellationToken cancellationToken)
    {
        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        ConfiguracaoVigente versao = await LerVersaoDaChamadaAsync(encaminhamento, cancellationToken).ConfigureAwait(false);
        return queServe(versao.Configuracao, encaminhamento.BancaId) is { } banca
            ? Result<CadastroNaVersao>.Success(new(versao, banca, encaminhamento))
            : Result<CadastroNaVersao>.Failure(AvaliacaoDaConvocacaoErrors.NaoEncontrada());
    }

    // Só a versão que a chamada segue diz se o cadastro que não está com a pessoa abre para ela.
    private async Task<CadastroPermitido?> QueAbreAsync(LeitorDosCadastros leitor, Guid avaliacaoId, CancellationToken cancellationToken)
    {
        CadastroRecebido? cadastro = await reader.ObterAsync(leitor.Visiveis, avaliacaoId, cancellationToken).ConfigureAwait(false);
        if (cadastro is null) return null;

        EncaminhamentoDaConvocacao encaminhamento = cadastro.Encaminhamento;
        ConfiguracaoVigente versao = await LerVersaoDaChamadaAsync(encaminhamento, cancellationToken).ConfigureAwait(false);
        if (BancaQueAnalisaCadastros.QueLe(versao.Configuracao, encaminhamento.BancaId) is not { } banca) return null;

        LeitorDosCadastros comOModo = leitor with
        {
            VersoesComVotacao = BancaQueAnalisaCadastros.DecidePorVotacao(banca) ? [encaminhamento.VersaoConfiguracaoId] : [],
        };
        return comOModo.PodeAbrir(cadastro) ? new(comOModo, cadastro, new(versao, banca, encaminhamento)) : null;
    }

    private async Task<ConfiguracaoVigente> LerVersaoDaChamadaAsync(
        EncaminhamentoDaConvocacao encaminhamento, CancellationToken cancellationToken) =>
        (await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(configuracoes, encaminhamento.ProcessoSeletivoId,
            [encaminhamento.VersaoConfiguracaoId], cancellationToken).ConfigureAwait(false))[encaminhamento.VersaoConfiguracaoId];

    private async Task<IReadOnlyCollection<Guid>> VersoesComVotacaoAsync(Guid bancaId, Guid processoId, CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> dasChamadas = await reader.ListarVersoesDasChamadasAsync(bancaId, cancellationToken).ConfigureAwait(false);
        IReadOnlyDictionary<Guid, ConfiguracaoVigente> versoes = await ConfiguracaoDaBancaDoAto.VersoesDasChamadasAsync(
            configuracoes, processoId, dasChamadas, cancellationToken).ConfigureAwait(false);
        return versoes.Where(versao => BancaQueAnalisaCadastros.QueAnalisa(versao.Value.Configuracao, bancaId) is { } banca
            && BancaQueAnalisaCadastros.DecidePorVotacao(banca)).Select(static versao => versao.Key).ToArray();
    }
}
