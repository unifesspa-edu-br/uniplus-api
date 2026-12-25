namespace Unifesspa.UniPlus.Selecao.Application.Services.ConvocadosDaBiopsicossocial;

using Unifesspa.UniPlus.Authorization.Abstractions;
using Unifesspa.UniPlus.Authorization.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Permissoes;
using Unifesspa.UniPlus.Selecao.Application.Services.AcessoPelaBanca;

/// <summary>O desfecho do acesso aos convocados de uma chamada; a chamada só vem quando o acesso é permitido.</summary>
public sealed record AcessoAChamadaDaBiopsicossocial(ResultadoDoAcesso Resultado, ChamadaDaBiopsicossocial? Chamada);

/// <summary>
/// Quem pode consultar os convocados para a avaliação biopsicossocial: quem tem a permissão e designação vigente, em qualquer função, em
/// alguma banca de etapa que faz essa avaliação, na versão vigente do edital. A designação a banca de outro tipo, ou declarada só na fase,
/// não vale. O acesso é decidido antes de qualquer leitura de chamada.
/// </summary>
public sealed class AcessoAosConvocadosDaBiopsicossocial(
    ConfiguracaoVigenteDoProcesso vigentes, ChamadasDaBiopsicossocial chamadas, IVerificadorDeAcesso verificador, TimeProvider relogio)
{
    private const PermissaoSelecao Permissao = PermissaoSelecao.ConvocadosDaAvaliacaoBiopsicossocialConsultar;

    /// <summary>O desfecho do pedido, já registrado; sem banca da avaliação no processo, é negado sem registro.</summary>
    /// <param name="verificadorDoPedido">A decisão de acesso, entregue por quem faz a exigência na rota.</param>
    /// <param name="processoId">O processo seletivo.</param>
    /// <param name="cancellationToken">Token de cancelamento.</param>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<ResultadoDoAcesso> ExigirAsync(
        IVerificadorDeAcesso verificadorDoPedido, Guid processoId, CancellationToken cancellationToken) =>
        await ExigenciaDeAlgumaAlternativa.ExigirAsync(verificadorDoPedido, processoId,
            await AlternativasAsync(processoId, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);

    /// <summary>O mesmo acesso e, só depois dele, a chamada; a que não tem convocados para a avaliação é negada.</summary>
    /// <exception cref="RegistroDeAcessoNaoGravadoException">O registro exigido não foi gravado.</exception>
    public async Task<AcessoAChamadaDaBiopsicossocial> ExigirNaChamadaAsync(
        IVerificadorDeAcesso verificadorDoPedido, Guid processoId, Guid chamadaId, CancellationToken cancellationToken)
    {
        ResultadoDoAcesso resultado = await ExigirAsync(verificadorDoPedido, processoId, cancellationToken).ConfigureAwait(false);
        if (resultado != ResultadoDoAcesso.Permitido) return new(resultado, null);
        ChamadaDaBiopsicossocial? chamada = await chamadas.ObterAsync(processoId, chamadaId, cancellationToken).ConfigureAwait(false);
        return new(chamada is null ? ResultadoDoAcesso.Negado : resultado, chamada);
    }

    /// <summary>
    /// Decide de novo no momento da leitura: a designação pode ter terminado depois da primeira decisão. Só a recusa é registrada aqui.
    /// </summary>
    internal async Task<Result<DecisaoPermitida>> DecidirAsync(Guid processoId, CancellationToken cancellationToken)
    {
        DecisaoDeAcesso? decisao = await ExigenciaDeAlgumaAlternativa.DecisaoDeterminanteAsync(verificador, processoId,
            await AlternativasAsync(processoId, cancellationToken).ConfigureAwait(false), cancellationToken).ConfigureAwait(false);
        if (decisao is DecisaoPermitida permitida) return Result<DecisaoPermitida>.Success(permitida);
        if (decisao is not null)
            await verificador.RegistrarDesfechoAsync([decisao], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return Result<DecisaoPermitida>.Failure(
            AcessoAoProcesso.RecusaOuNaoEncontrado(decisao?.Resultado ?? ResultadoDoAcesso.Negado, AcessoAoProcesso.NaoEncontrado()));
    }

    /// <summary>Decide de novo e registra o pedido, antes de uma leitura que alcança pessoas que a resposta não mostra uma a uma.</summary>
    internal async Task<Result<DecisaoPermitida>> DecidirERegistrarAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<DecisaoPermitida> decisao = await DecidirAsync(processoId, cancellationToken).ConfigureAwait(false);
        if (decisao.IsSuccess)
            await verificador.RegistrarDesfechoAsync([decisao.Value!], IntencaoDoRegistro.Pedido, cancellationToken).ConfigureAwait(false);
        return decisao;
    }

    // Sem processo ou sem versão vigente não há banca em que decidir; outra falha de leitura é erro do sistema.
    private async Task<IReadOnlyList<AlternativaDeAcesso>> AlternativasAsync(Guid processoId, CancellationToken cancellationToken)
    {
        Result<ConfiguracaoVigente> vigente = await vigentes.LerAsync(processoId, relogio.GetUtcNow(), cancellationToken).ConfigureAwait(false);
        if (vigente.IsSuccess)
            return [.. AtoAutorizadoDaBanca.ContextosDaAvaliacaoBiopsicossocial(vigente.Value!).Select(static ato => new AlternativaDeAcesso(ato, Permissao))];
        return ResolvedorDoAtoDaBancaDoInep.EhProcessoSemConfiguracaoVigente(vigente.Error!)
            ? [] : throw ResolvedorDoAtoDaBancaDoInep.FalhaDeLeitura(vigente.Error!);
    }
}
