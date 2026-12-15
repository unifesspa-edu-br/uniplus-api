namespace Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;

/// <summary>O estado de uma pessoa cadastrada para assinar como o repositório o encontra gravado, já decifrado.</summary>
/// <param name="Id">O identificador do cadastro.</param>
/// <param name="Nome">O nome cadastrado.</param>
/// <param name="Cpf">O CPF decifrado.</param>
/// <param name="Email">O e-mail decifrado.</param>
/// <param name="Telefone">O telefone decifrado.</param>
/// <param name="UnidadeId">A unidade da pessoa.</param>
/// <param name="Situacao">A situação do cadastro.</param>
/// <param name="ReferenciaDoConvite">A referência do convite, que não muda.</param>
/// <param name="Aceite">O estado do aceite do papel.</param>
/// <param name="VersaoDoCadastro">A versão do cadastro.</param>
/// <param name="AvisoDeAceiteEmAberto">O pedido de e-mail do convite em aberto, se houver.</param>
/// <param name="Carimbos">A auditoria e a exclusão lógica.</param>
public sealed record PessoaCadastradaGravada(
    Guid Id,
    string Nome,
    Cpf Cpf,
    Email Email,
    Telefone Telefone,
    Guid UnidadeId,
    SituacaoDoCadastroDeAssinante Situacao,
    Guid ReferenciaDoConvite,
    AceiteDoPapelDeAssinante Aceite,
    int VersaoDoCadastro,
    Guid? AvisoDeAceiteEmAberto,
    CarimbosDaPessoaGravada Carimbos);

/// <summary>Auditoria e exclusão lógica de um cadastro gravado.</summary>
public sealed record CarimbosDaPessoaGravada(
    DateTimeOffset CriadaEm,
    DateTimeOffset? AtualizadaEm,
    string? CriadaPor,
    string? AtualizadaPor,
    DateTimeOffset? RemovidaEm,
    string? RemovidaPor);
