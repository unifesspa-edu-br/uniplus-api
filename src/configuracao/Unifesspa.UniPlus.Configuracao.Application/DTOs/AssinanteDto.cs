namespace Unifesspa.UniPlus.Configuracao.Application.DTOs;

using Unifesspa.UniPlus.Application.Abstractions.Respostas;
using Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

/// <summary>
/// A pessoa cadastrada para assinar, como a gestão da unidade a vê: CPF mascarado e sem contatos, que só a leitura
/// registrada de contatos entrega. <see cref="VersaoDoCadastro"/> é o valor do <c>ETag</c> das escritas.
/// </summary>
public sealed record AssinanteDto(
    Guid Id,
    string Nome,
    string CpfMascarado,
    Guid UnidadeId,
    CodigoComRotulo<SituacaoDoCadastroDeAssinante> Situacao,
    bool AceiteVigente,
    int RevisaoDoAceite,
    DateTimeOffset? PrimeiroAceiteEm,
    DateTimeOffset? UltimoAceiteEm,
    int VersaoDoCadastro);

/// <summary>O e-mail e o telefone da pessoa, entregues só pela leitura de contatos registrada.</summary>
public sealed record ContatosDoAssinanteDto(Guid Id, string Email, string Telefone);

/// <summary>O que a própria pessoa vê ao abrir o convite: o nome cadastrado, a unidade e a revisão que vai confirmar.</summary>
public sealed record ConviteDeAssinanteDto(string Nome, string NomeDaUnidade, int RevisaoDoAceite);
