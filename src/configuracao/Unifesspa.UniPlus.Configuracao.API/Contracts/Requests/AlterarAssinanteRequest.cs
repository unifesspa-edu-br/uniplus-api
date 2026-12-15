namespace Unifesspa.UniPlus.Configuracao.API.Contracts.Requests;

using System.ComponentModel;

using Unifesspa.UniPlus.Configuracao.Application.Commands.Assinantes;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// Corpo da alteração de nome e contatos. Campo omitido conserva o valor atual; campo informado como <c>null</c> é
/// recusado. A diferença entre omitido e nulo vem de o desserializador chamar a atribuição só dos campos presentes no
/// documento, inclusive com valor nulo.
/// </summary>
public sealed class AlterarAssinanteRequest
{
    private string? _nome;
    private string? _email;
    private string? _telefone;
    private bool _nomeInformado;
    private bool _emailInformado;
    private bool _telefoneInformado;

    /// <summary>Novo nome; omitido, conserva o atual.</summary>
    [Description("Omitido, conserva o valor atual; nulo é recusado (422).")]
    public string? Nome
    {
        get => _nome;
        init
        {
            _nome = value;
            _nomeInformado = true;
        }
    }

    /// <summary>Novo e-mail; omitido, conserva o atual.</summary>
    [Description("Omitido, conserva o valor atual; nulo é recusado (422).")]
    public string? Email
    {
        get => _email;
        init
        {
            _email = value;
            _emailInformado = true;
        }
    }

    /// <summary>Novo telefone; omitido, conserva o atual.</summary>
    [Description("Omitido, conserva o valor atual; nulo é recusado (422).")]
    public string? Telefone
    {
        get => _telefone;
        init
        {
            _telefone = value;
            _telefoneInformado = true;
        }
    }

    /// <summary>Os campos informados como nulo, que a fronteira recusa.</summary>
    public IReadOnlyList<FieldError> NulosInformados() =>
    [
        .. Recusa(_nomeInformado && _nome is null, "nome"),
        .. Recusa(_emailInformado && _email is null, "email"),
        .. Recusa(_telefoneInformado && _telefone is null, "telefone"),
    ];

    /// <summary>O comando, com a revisão esperada informada no <c>If-Match</c>.</summary>
    public AlterarNomeEContatosDoAssinanteCommand ParaComando(Guid unidadeId, Guid id, int? versaoEsperada) =>
        new(unidadeId, id, versaoEsperada, _nome, _email, _telefone);

    private static IEnumerable<FieldError> Recusa(bool nulo, string campo) =>
        nulo ? [RecusasDoCadastroDeAssinantes.CampoNaoAceitaNulo(campo)] : [];
}
