namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

using Unifesspa.UniPlus.Autorizacao.Application.Commands.RevisoesDasConcessoes;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>O pedido recém-criado e o perfil em que ele nasceu, prontos para gravar.</summary>
public sealed record NovoPedido(PedidoDeConcessao Pedido, Perfil Perfil);

/// <summary>
/// O que a criação do pedido confere antes de gravar: o perfil que se pode pedir e as regras do agregado, que o domínio
/// confere, e as conferências que leem o banco (<see cref="ConsultasDoNovoPedido"/>): a unidade do escopo, o Termo de
/// Confidencialidade e Responsabilidade, os papéis de governança incompatíveis e o pedido ativo igual. Todas rodam quando o dado delas foi aceito, e
/// as recusas saem juntas, na ordem: perfil, escopo, justificativa, validade, beneficiário, unidade, termo, papéis e pedido
/// duplicado (ADR-0125).
/// </summary>
public sealed class ConferenciaDoNovoPedido
{
    private readonly PerfilParaPedir _perfis;
    private readonly IDominiosInstitucionais _dominios;
    private readonly ICatalogoDePermissoesConsultavel _catalogo;
    private readonly ConsultasDoNovoPedido _consultas;
    private readonly TimeProvider _clock;

    public ConferenciaDoNovoPedido(
        PerfilParaPedir perfis,
        IDominiosInstitucionais dominios,
        ICatalogoDePermissoesConsultavel catalogo,
        ConsultasDoNovoPedido consultas,
        TimeProvider clock)
    {
        _perfis = perfis ?? throw new ArgumentNullException(nameof(perfis));
        _dominios = dominios ?? throw new ArgumentNullException(nameof(dominios));
        _catalogo = catalogo ?? throw new ArgumentNullException(nameof(catalogo));
        _consultas = consultas ?? throw new ArgumentNullException(nameof(consultas));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    /// <summary>
    /// Cria o pedido sem gravar, ou devolve as recusas. A leitura do perfil o trava com <c>FOR SHARE</c> até o fim da
    /// transação: a troca de vigência, que o trava para escrita, espera ou conflita, e o pedido nasce sempre na versão que
    /// de dado está em vigor. O termo, quando exigido, é lido em seguida, sob a trava compartilhada da vigência. A revisão das
    /// concessões que bloqueia o perfil, e a recusa do solicitante, valem sozinhas.
    /// </summary>
    internal async Task<Result<NovoPedido>> ConferirAsync(
        CriarPedidoDeConcessaoCommand command, PessoaNoToken solicitante, CancellationToken cancellationToken)
    {
        Result<Perfil>? lido = command.PerfilId is { } perfilId
            ? await _perfis.ObterAsync(perfilId, cancellationToken).ConfigureAwait(false)
            : null;
        if (lido is { IsFailure: true } && lido.Error!.Code != PerfilErrorCodes.NaoEncontrado)
        {
            return Result<NovoPedido>.Failure(lido.Error);
        }

        return await ConferirComPerfilAsync(command, solicitante, lido, cancellationToken).ConfigureAwait(false);
    }

    private async Task<Result<NovoPedido>> ConferirComPerfilAsync(
        CriarPedidoDeConcessaoCommand command, PessoaNoToken solicitante, Result<Perfil>? lido, CancellationToken cancellationToken)
    {
        DateTimeOffset agora = _clock.GetUtcNow();
        PartesDoPedido partes = new(solicitante, command.BeneficiarioEmail);
        ResultadoDaCriacaoDoPedido criacao = Criar(command, partes, lido, agora);
        Identidade? beneficiario = partes.ParaSiMesmo ? solicitante.Identidade : null;

        return criacao.RecusaDoSolicitante is { } recusa
            ? Result<NovoPedido>.Failure(recusa)
            : await ConcluirAsync(new(command, criacao, lido?.Value, beneficiario, agora), cancellationToken).ConfigureAwait(false);
    }

    private ResultadoDaCriacaoDoPedido Criar(
        CriarPedidoDeConcessaoCommand command, PartesDoPedido partes, Result<Perfil>? lido, DateTimeOffset agora)
    {
        DeclaracaoDoPedido declaracao = new(command.Justificativa ?? string.Empty, command.ValidaAteSugerida, command.AnexaraDocumento);

        return lido is null ? CriacaoDoPedido.RecusarSemPerfil(partes, declaracao, _dominios, agora)
            : lido.IsFailure ? CriacaoDoPedido.RecusarPerfilInexistente(partes, declaracao, _dominios, agora, lido.Error!)
            : CriacaoDoPedido.Criar(partes, lido.Value!, EscopoDaConcessao.Da(command.UnidadeId), declaracao, _dominios, _catalogo, agora);
    }

    private async Task<Result<NovoPedido>> ConcluirAsync(ConsultaDoNovoPedido consulta, CancellationToken cancellationToken)
    {
        RecusasDasConsultas consultas = await _consultas.ConferirAsync(consulta, cancellationToken).ConfigureAwait(false);
        List<FieldError> erros = [.. consulta.Criacao.Errors, .. consultas.Erros];
        if (erros.Count > 0)
        {
            return Result<NovoPedido>.ValidationFailure(erros);
        }

        Result fixado = consulta.Criacao.Value!.FixarTermo(consultas.Termo!, consulta.Agora);

        return fixado.IsFailure
            ? Result<NovoPedido>.ValidationFailure(fixado.Errors)
            : Result<NovoPedido>.Success(new NovoPedido(consulta.Criacao.Value!, consulta.Perfil!));
    }
}
