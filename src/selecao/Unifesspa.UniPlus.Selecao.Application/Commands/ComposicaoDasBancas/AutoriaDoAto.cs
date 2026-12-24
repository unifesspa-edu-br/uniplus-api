namespace Unifesspa.UniPlus.Selecao.Application.Commands.ComposicaoDasBancas;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>Quem pratica o ato, pelo token da requisição, e o instante dele, lido uma vez do relógio.</summary>
public sealed class AutoriaDoAto(IUserContext usuario, TimeProvider relogio)
{
    public PessoaDaBanca Autora() => GravacaoDaComposicao.Autor(usuario);

    /// <summary>Quem pratica o ato, com o nome que o token traz, para o histórico que a unidade lê.</summary>
    public PessoaDaBanca AutoraComNome() => new(usuario.Issuer!, usuario.UserId!, usuario.NomeCompleto);

    public DateTimeOffset Agora() => relogio.GetUtcNow();
}
