namespace Unifesspa.UniPlus.Autorizacao.Application.Commands.Pedidos;

using Unifesspa.UniPlus.Autorizacao.Domain.Entities;
using Unifesspa.UniPlus.Autorizacao.Domain.Interfaces;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;

/// <summary>
/// A leitura do Termo de Confidencialidade e Responsabilidade que a criação do pedido confere e fixa. Só o pedido de perfil protegido lê a vigência, e a lê
/// com <c>FOR SHARE</c> até o fim da transação, depois da trava do perfil e antes da inserção do pedido (ADR-0162): a
/// publicação concorrente espera esta criação, e a criação que chega durante a publicação espera e relê a versão nova.
/// </summary>
public sealed class FixacaoDoTermo
{
    private readonly ITermoDeConfidencialidadeRepository _termos;
    private readonly ICatalogoDePermissoesConsultavel _catalogo;

    public FixacaoDoTermo(ITermoDeConfidencialidadeRepository termos, ICatalogoDePermissoesConsultavel catalogo)
    {
        ArgumentNullException.ThrowIfNull(termos);
        ArgumentNullException.ThrowIfNull(catalogo);

        _termos = termos;
        _catalogo = catalogo;
    }

    /// <summary>O termo como a criação o encontra: a vigência lida sob a trava só se o perfil o exige, e a versão apresentada.</summary>
    internal async Task<TermoNaCriacao> LerAsync(Perfil perfil, Guid? apresentada, CancellationToken cancellationToken)
    {
        bool exigido = ExigenciaDoTermo.Do(perfil, _catalogo);
        VersaoDoTermoDeConfidencialidade? vigente = exigido
            ? await _termos.ObterVigenteSobTravaCompartilhadaAsync(cancellationToken).ConfigureAwait(false)
            : null;

        return new TermoNaCriacao(vigente, apresentada, exigido);
    }
}
