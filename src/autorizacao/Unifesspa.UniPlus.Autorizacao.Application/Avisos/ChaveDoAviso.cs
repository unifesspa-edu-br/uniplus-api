namespace Unifesspa.UniPlus.Autorizacao.Application.Avisos;

using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;

/// <summary>
/// A chave de um aviso: o tipo, o dado, o marco, para o que um dado emite mais de uma vez, e a identidade de quem recebe.
/// O destinatário é a identidade da pessoa, nunca o endereço: se o e-mail mudar entre duas gerações do mesmo dado, a
/// chave é a mesma. O identificador calculado da chave é pseudonimizado: quem conhece o dado e uma identidade candidata
/// o recalcula.
/// </summary>
public sealed record ChaveDoAviso(TipoDeAviso Tipo, Guid DadoId, string Marco, Identidade Destinatario)
{
    /// <summary>Os textos que identificam o aviso, na ordem que compõe o identificador; método, para não entrar no <c>ToString()</c> do record.</summary>
    internal string[] Componentes() =>
        [Tipo.Codigo(), DadoId.ToString("N"), Marco, Destinatario.Emissor, Destinatario.ContaId];
}
