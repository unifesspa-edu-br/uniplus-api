namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

using Unifesspa.UniPlus.Autorizacao.Application.Abstractions;
using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Governance.Contracts;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O que a criação do pedido confere lendo o banco, na ordem das recusas: a unidade do escopo, o Termo de Confidencialidade e Responsabilidade, os
/// papéis incompatíveis e o pedido ativo igual. Cada conferência roda quando o dado dela foi aceito, e as recusas se somam às
/// do domínio (ADR-0125).
/// </summary>
public sealed class ConsultasDoNovoPedido
{
    private const string CampoDaUnidade = "unidadeId";

    private readonly ILeitorDeUnidade _unidades;
    private readonly FixacaoDoTermo _termo;
    private readonly IIncompatibilidadeDosPapeis _papeis;
    private readonly IPedidoDeConcessaoRepository _pedidos;

    public ConsultasDoNovoPedido(
        ILeitorDeUnidade unidades, FixacaoDoTermo termo, IIncompatibilidadeDosPapeis papeis, IPedidoDeConcessaoRepository pedidos)
    {
        _unidades = unidades ?? throw new ArgumentNullException(nameof(unidades));
        _termo = termo ?? throw new ArgumentNullException(nameof(termo));
        _papeis = papeis ?? throw new ArgumentNullException(nameof(papeis));
        _pedidos = pedidos ?? throw new ArgumentNullException(nameof(pedidos));
    }

    internal async Task<RecusasDasConsultas> ConferirAsync(ConsultaDoNovoPedido consulta, CancellationToken cancellationToken)
    {
        List<FieldError> erros = [];
        string? escopo = await ConferirUnidadeAsync(consulta, erros, cancellationToken).ConfigureAwait(false);
        TermoNaCriacao? termo = await ConferirTermoAsync(consulta, erros, cancellationToken).ConfigureAwait(false);
        await ConferirPapeisAsync(consulta, erros, cancellationToken).ConfigureAwait(false);
        if (escopo is not null)
        {
            await ConferirDuplicadoAsync(consulta, escopo, erros, cancellationToken).ConfigureAwait(false);
        }

        return new RecusasDasConsultas(erros, termo);
    }

    // O nome do escopo, para a mensagem do pedido duplicado; nulo quando a unidade não existe.
    private async Task<string?> ConferirUnidadeAsync(ConsultaDoNovoPedido consulta, List<FieldError> erros, CancellationToken cancellationToken)
    {
        if (consulta.Command.UnidadeId is not { } unidade)
        {
            return NomeDoEscopo.Instituicao;
        }

        UnidadeView? lida = await _unidades.ObterPorIdAsync(unidade, cancellationToken).ConfigureAwait(false);
        if (lida is null)
        {
            erros.Add(new FieldError(CampoDaUnidade, PedidoHandlerErros.UnidadeInexistente(unidade)));
        }

        return lida?.Nome;
    }

    // O termo só depende do perfil aceito, e não do pedido: a recusa dele não exige que o pedido exista.
    private async Task<TermoNaCriacao?> ConferirTermoAsync(ConsultaDoNovoPedido consulta, List<FieldError> erros, CancellationToken cancellationToken)
    {
        if (consulta.Perfil is not { } perfil || !consulta.Criacao.PerfilAceito)
        {
            return null;
        }

        TermoNaCriacao termo = await _termo.LerAsync(perfil, consulta.Command.TermoVersaoApresentadaId, cancellationToken).ConfigureAwait(false);
        erros.AddRange(termo.Recusa()?.Errors ?? []);

        return termo;
    }

    // Só o pedido para si mesmo já conhece o beneficiário; o pedido para outra pessoa confere no aceite. A conferência
    // definitiva é a da aprovação, sob a trava da pessoa: aqui não se trava, porque a criação não concede.
    private async Task ConferirPapeisAsync(ConsultaDoNovoPedido consulta, List<FieldError> erros, CancellationToken cancellationToken)
    {
        if (consulta.Beneficiario is { } beneficiario
            && consulta.Perfil is { } perfil
            && consulta.Criacao is { PerfilAceito: true, EmailAceito: not null }
            && await _papeis.TemPapelIncompativelAsync(beneficiario, perfil.Id, consulta.Agora, cancellationToken).ConfigureAwait(false))
        {
            erros.Add(new FieldError(null, PedidoHandlerErros.PapeisIncompativeis()));
        }
    }

    // Não exige perfil ativo nem escopo válido: o pedido igual já está ativo de qualquer modo. A corrida entre dois pedidos
    // iguais é do índice único, que a gravação traduz.
    private async Task ConferirDuplicadoAsync(ConsultaDoNovoPedido consulta, string escopo, List<FieldError> erros, CancellationToken cancellationToken)
    {
        if (consulta.Perfil is { } perfil
            && consulta.Criacao.EmailAceito is { } email
            && await _pedidos.ExisteAtivoIgualAsync(email, perfil.Id, consulta.Command.UnidadeId, cancellationToken).ConfigureAwait(false))
        {
            erros.Add(new FieldError(null, PedidoHandlerErros.PedidoDuplicado(perfil.Nome, escopo)));
        }
    }
}

/// <param name="Command">O pedido como o cliente o enviou.</param>
/// <param name="Criacao">O que o domínio conferiu: o e-mail aceito e se o perfil aceita pedido.</param>
/// <param name="Perfil">O perfil lido; nulo quando não foi informado ou não existe.</param>
/// <param name="Beneficiario">A identidade do beneficiário já conhecida, que é a do solicitante no pedido para si mesmo.</param>
/// <param name="Agora">O instante da criação.</param>
internal sealed record ConsultaDoNovoPedido(
    CriarPedidoDeConcessaoCommand Command, ResultadoDaCriacaoDoPedido Criacao, Perfil? Perfil, Identidade? Beneficiario, DateTimeOffset Agora);

/// <param name="Erros">As recusas das consultas, na ordem das conferências.</param>
/// <param name="Termo">O termo lido, para fixá-lo no pedido; nulo quando o perfil não foi aceito.</param>
internal sealed record RecusasDasConsultas(IReadOnlyList<FieldError> Erros, TermoNaCriacao? Termo);
