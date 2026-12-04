namespace Unifesspa.UniPlus.Autorizacao.Domain.Entities;

using Unifesspa.UniPlus.Autorizacao.Domain.Errors;
using Unifesspa.UniPlus.Autorizacao.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Results;

/// <summary>
/// O registro único da vigência do Termo de Confidencialidade e Responsabilidade: qual versão vale agora e quantas já se publicaram. A
/// vigente é sempre a publicada mais recente (UNI-REQ-0377); não há revogação de versão, e a correção é publicar outra.
/// </summary>
/// <remarks>
/// A linha deste registro é a trava da vigência na ordem única da ADR-0162: a publicação a toma para escrita, e a criação
/// de pedido protegido, compartilhada. O registro existe desde a carga inicial, sem versão vigente.
/// </remarks>
public sealed class TermoDeConfidencialidade : EntityBase
{
    /// <summary>Identificador fixo do registro único, gravado pela carga inicial.</summary>
    public static readonly Guid RegistroUnicoId = new("019a0000-0000-7000-8000-0000000000a1");

    private const string MensagemDaVigenteAlterada =
        "Outra versão do termo foi publicada depois que a tela foi aberta. Confira a versão vigente antes de publicar outra.";

    /// <summary>A versão em vigor; nula até a primeira publicação.</summary>
    public Guid? VersaoVigenteId { get; private set; }

    /// <summary>O número da última versão publicada; zero antes da primeira.</summary>
    public int UltimoNumero { get; private set; }

    /// <summary>Número da versão exigida; zero antes da primeira publicação.</summary>
    public int NumeroDaVersaoExigida { get; private set; }

    // Construtor de materialização do EF Core.
    private TermoDeConfidencialidade()
    {
    }

    /// <summary>O registro único como a carga inicial o grava: sem versão vigente e com a numeração em zero.</summary>
    public static TermoDeConfidencialidade RegistroInicial() => new() { Id = RegistroUnicoId, UltimoNumero = 0, NumeroDaVersaoExigida = 0 };

    /// <summary>
    /// Publica a versão seguinte e a torna vigente. Recusa com conflito se a vigente não é a que o publicador viu, e recusa
    /// o texto igual ao da vigente, que não teria o que publicar.
    /// </summary>
    /// <param name="vigente">A versão vigente lida sob a trava; nula antes da primeira publicação.</param>
    /// <param name="vigenteEsperada">A vigente que o publicador viu na tela; nula se ele não viu nenhuma.</param>
    public Result<VersaoDoTermoDeConfidencialidade> Publicar(ConteudoDoTermo conteudo, Identidade autor, VersaoDoTermoDeConfidencialidade? vigente, Guid? vigenteEsperada, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(conteudo);
        ArgumentNullException.ThrowIfNull(autor);

        if (RecusaDaPublicacao(conteudo, vigente, vigenteEsperada) is { } recusa)
        {
            return Result<VersaoDoTermoDeConfidencialidade>.ValidationFailure([recusa]);
        }

        VersaoDoTermoDeConfidencialidade nova = VersaoDoTermoDeConfidencialidade.Registrar(Id, UltimoNumero + 1, conteudo, autor, instante);
        TornarVigente(nova);

        return Result<VersaoDoTermoDeConfidencialidade>.Success(nova);
    }

    public Result<AceiteDoTermoDeConfidencialidade> AceitarNoUso(
        VersaoDoTermoDeConfidencialidade? vigente, Guid versaoAceitaId, Identidade pessoa,
        IReadOnlyCollection<Guid> concessoesPendentes, DateTimeOffset instante)
    {
        ArgumentNullException.ThrowIfNull(pessoa);
        ArgumentNullException.ThrowIfNull(concessoesPendentes);
        if (vigente?.Id != VersaoVigenteId)
        {
            throw new InvalidOperationException("A versão informada não é a vigente do registro do termo.");
        }
        DomainError? recusa = RecusaDoAceite(vigente, versaoAceitaId, concessoesPendentes);
        return recusa is not null
            ? Result<AceiteDoTermoDeConfidencialidade>.Failure(recusa)
            : Result<AceiteDoTermoDeConfidencialidade>.Success(AceiteDoTermoDeConfidencialidade.RegistrarNoUso(vigente!, pessoa, concessoesPendentes, instante));
    }

    private static DomainError? RecusaDoAceite(VersaoDoTermoDeConfidencialidade? vigente, Guid versaoAceitaId, IReadOnlyCollection<Guid> concessoes) =>
        vigente is null ? new(TermoErrorCodes.SemVersaoVigente, "Não há versão vigente do termo.")
        : concessoes.Count == 0 ? new(TermoErrorCodes.SemAceitePendente, "Você já aceitou a versão exigida do Termo de Confidencialidade e Responsabilidade, ou não tem perfil que o exija. Nada foi registrado.")
        : vigente.Id != versaoAceitaId ? new(TermoErrorCodes.VigenteAlterado, "Outra versão do termo foi publicada depois que a tela foi aberta. Leia a versão nova e aceite de novo.")
        : null;

    private void TornarVigente(VersaoDoTermoDeConfidencialidade nova)
    {
        UltimoNumero = nova.Numero;
        VersaoVigenteId = nova.Id;
        if (nova.ExigeNovoAceite)
        {
            NumeroDaVersaoExigida = nova.Numero;
        }
    }

    private FieldError? RecusaDaPublicacao(ConteudoDoTermo conteudo, VersaoDoTermoDeConfidencialidade? vigente, Guid? vigenteEsperada)
    {
        if (vigente?.Id != VersaoVigenteId)
        {
            throw new InvalidOperationException($"A versão informada como vigente não é a {VersaoVigenteId} do registro do termo.");
        }
        if (vigenteEsperada != VersaoVigenteId)
        {
            return new(null, new DomainError(TermoErrorCodes.VigenteAlterado, MensagemDaVigenteAlterada));
        }

        return RecusaDoConteudo(conteudo, vigente);
    }

    private FieldError? RecusaDoConteudo(ConteudoDoTermo conteudo, VersaoDoTermoDeConfidencialidade? vigente) =>
        vigente is not null && string.Equals(vigente.Resumo, conteudo.Resumo, StringComparison.Ordinal)
            ? new(null, new DomainError(TermoErrorCodes.TextoIgualAoVigente, "O texto é igual ao da versão vigente; não há o que publicar."))
            : UltimoNumero == 0 && !conteudo.ExigeNovoAceite
                ? new("exigeNovoAceiteDeQuemJaTemAcesso", new DomainError(CodigosDeValidacao.Regra, "A primeira versão do termo é sempre exigida de quem tem perfil protegido. Informe que ela exige novo aceite."))
                : null;
}
