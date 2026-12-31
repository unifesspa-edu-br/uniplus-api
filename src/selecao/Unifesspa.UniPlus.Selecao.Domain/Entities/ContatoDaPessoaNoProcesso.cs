namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Portarias;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// Telefone e e-mail que a unidade informa para falar com a pessoa no processo. Há um registro por processo e conta, e o mesmo contato
/// vale para todas as portarias do processo. Não altera a conta.
/// </summary>
public sealed class ContatoDaPessoaNoProcesso : EntityBase
{
    public Guid ProcessoSeletivoId { get; private set; }
    public string Emissor { get; private set; } = null!;
    public string ContaId { get; private set; } = null!;
    public Telefone Telefone { get; private set; } = null!;
    public Email Email { get; private set; } = null!;
    /// <summary>A leitura do contato não traz o e-mail institucional.</summary>
    public Email? EmailInstitucional { get; private set; }

    private ContatoDaPessoaNoProcesso() { }

    public static ContatoDaPessoaNoProcesso Criar(Guid processoSeletivoId, PessoaDaBanca pessoa, ContatoInformado contato)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(processoSeletivoId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(pessoa);
        ContatoDaPessoaNoProcesso criado = new() { ProcessoSeletivoId = processoSeletivoId, Emissor = pessoa.Emissor, ContaId = pessoa.ContaId };
        criado.Alterar(contato);
        return criado;
    }

    /// <summary>O contato como está gravado, depois de decifrado.</summary>
    internal static ContatoDaPessoaNoProcesso Reconstituir(Guid id, Guid processoSeletivoId, PessoaDaBanca pessoa, ContatoInformado contato)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        ContatoDaPessoaNoProcesso lido = new() { Id = id, ProcessoSeletivoId = processoSeletivoId, Emissor = pessoa.Emissor, ContaId = pessoa.ContaId };
        lido.Alterar(contato);
        return lido;
    }

    public void GravarEmailInstitucional(Email emailInstitucional)
    {
        ArgumentNullException.ThrowIfNull(emailInstitucional);
        EmailInstitucional = emailInstitucional;
    }

    public void Alterar(ContatoInformado contato)
    {
        ArgumentNullException.ThrowIfNull(contato);
        Telefone = contato.Telefone;
        Email = contato.Email;
    }
}
