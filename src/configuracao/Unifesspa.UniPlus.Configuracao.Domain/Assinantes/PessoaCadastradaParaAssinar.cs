namespace Unifesspa.UniPlus.Configuracao.Domain.Assinantes;

using Unifesspa.UniPlus.Configuracao.Domain.Errors;
using Unifesspa.UniPlus.Kernel.Domain.Entities;
using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;

using static RegrasDoCadastroDeAssinantes;

/// <summary>
/// Pessoa cadastrada pela gestão de uma unidade para assinar documentos (ADR-0193). Nasce ativa, com aceite pendente e
/// sem conta vinculada; a conta autenticada se vincula no primeiro aceite. O agregado guarda os dados em claro: a cifra
/// é da infraestrutura. O nome, o CPF, o e-mail, o telefone e a conta nunca entram em mensagem de erro.
/// </summary>
/// <remarks>
/// <see cref="VersaoDoCadastro"/> soma 1 a cada mudança e serve de precondição às escritas da gestão; a revisão do
/// <see cref="Aceite"/> é outro contador, o que a pessoa confirma. A remoção lógica só vale para quem nunca aceitou.
/// </remarks>
public sealed class PessoaCadastradaParaAssinar : SoftDeletableEntity, IAuditableEntity
{
    public string Nome { get; private set; } = null!;
    public Cpf Cpf { get; private set; } = null!;
    public Email Email { get; private set; } = null!;
    public Telefone Telefone { get; private set; } = null!;
    public Guid UnidadeId { get; private set; }
    public SituacaoDoCadastroDeAssinante Situacao { get; private set; }
    public Guid ReferenciaDoConvite { get; private set; }
    public AceiteDoPapelDeAssinante Aceite { get; private set; } = null!;
    public int VersaoDoCadastro { get; private set; }

    /// <summary>O pedido de e-mail do convite ainda em aberto, para ser cancelado quando um aviso novo o substitui.</summary>
    public Guid? AvisoDeAceiteEmAberto { get; private set; }
    public string? CreatedBy { get; private set; }
    public string? UpdatedBy { get; private set; }

    private PessoaCadastradaParaAssinar()
    {
    }

    public bool Ativa => Situacao == SituacaoDoCadastroDeAssinante.Ativa;

    public bool AceiteVigente => Ativa && Aceite.Vigente;

    public bool AceitePendente => Ativa && Aceite.Pendente;

    public bool PodeSerEscolhida => AceiteVigente && Aceite.ContaVinculada;

    public static Result<PessoaCadastradaParaAssinar> Cadastrar(string? nome, Cpf cpf, Email email, Telefone telefone, Guid unidadeId, Guid referenciaDoConvite)
    {
        ArgumentNullException.ThrowIfNull(cpf);
        ArgumentOutOfRangeException.ThrowIfEqual(referenciaDoConvite, Guid.Empty);
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(telefone);
        List<FieldError> recusas = RecusasDoCadastro(nome, unidadeId);
        return recusas.Count > 0
            ? Result<PessoaCadastradaParaAssinar>.ValidationFailure(recusas)
            : Result<PessoaCadastradaParaAssinar>.Success(Novo(nome?.Trim() ?? string.Empty, cpf, email, telefone, unidadeId, referenciaDoConvite));
    }

    public static FieldError? RecusaDoNomeInformado(string? nome) => RecusaDoNome(nome);

    /// <summary>Guarda o pedido do aviso que passa a valer e soma uma versão ao cadastro.</summary>
    public void RegistrarAvisoDeAceite(Guid pedidoDeEmailId)
    {
        AvisoDeAceiteEmAberto = pedidoDeEmailId;
        VersaoDoCadastro++;
    }

    /// <summary>Esquece o pedido do aviso, porque o aceite foi confirmado; não muda a versão.</summary>
    public void EncerrarAvisoDeAceite() => AvisoDeAceiteEmAberto = null;

    public Result Transferir(Guid unidadeDeDestinoId)
    {
        FieldError? recusa = RecusaDaTransferencia(unidadeDeDestinoId);
        if (recusa is not null) return Result.ValidationFailure([recusa]);
        UnidadeId = unidadeDeDestinoId;
        Aceite = Aceite.ComNovaRevisao();
        VersaoDoCadastro++;
        return Result.Success();
    }

    public Result Reativar()
    {
        if (Ativa)
        {
            return Result.Failure(Erro(CadastroDeAssinantesErrorCodes.PessoaJaAtiva, "A pessoa já está ativa."));
        }

        Situacao = SituacaoDoCadastroDeAssinante.Ativa;
        Aceite = Aceite.ComNovaRevisao();
        VersaoDoCadastro++;
        return Result.Success();
    }

    public Result Desativar()
    {
        if (!Ativa)
        {
            return Result.Failure(Erro(CadastroDeAssinantesErrorCodes.PessoaJaInativa, "A pessoa já está inativa."));
        }

        Situacao = SituacaoDoCadastroDeAssinante.Inativa;
        VersaoDoCadastro++;
        return Result.Success();
    }

    /// <summary>
    /// Troca nome, e-mail ou telefone, conservando o aceite. Parâmetro <see langword="null"/> conserva o valor atual:
    /// quem distingue campo omitido de campo nulo informado é a fronteira da API.
    /// </summary>
    public Result AlterarNomeOuContatos(string? nome, Email? email, Telefone? telefone)
    {
        FieldError? recusa = nome is null ? null : RecusaDoNome(nome);
        if (recusa is not null) return Result.ValidationFailure([recusa]);
        Aplicar(nome?.Trim() ?? Nome, email ?? Email, telefone ?? Telefone);
        return Result.Success();
    }

    /// <summary>
    /// Confere que a remoção lógica é permitida, o que só vale para quem nunca aceitou o papel. A marca de exclusão
    /// é gravada pelo repositório.
    /// </summary>
    public Result Remover()
    {
        if (Aceite.JaAceitou)
        {
            return Result.Failure(Erro(CadastroDeAssinantesErrorCodes.RemocaoDeQuemJaAceitou, "Quem já aceitou o papel não pode ser removido; desative o cadastro."));
        }

        VersaoDoCadastro++;
        return Result.Success();
    }

    /// <summary>
    /// Confirma o aceite da revisão que a pessoa viu, pela conta autenticada. Exige pessoa ativa e aceite pendente,
    /// vincula a conta se ainda não houver e recusa conta diferente da vinculada. Repetir a confirmação já feita é
    /// recusado por falta de pendência. As recusas de situação e de conta se somam; a revisão só é
    /// conferida depois delas.
    /// </summary>
    public Result ConfirmarAceite(string emissor, string codigoDaConta, int revisaoInformada, DateTimeOffset instante)
    {
        if (ContaNaoIdentificada(emissor, codigoDaConta))
            return Result.Failure(Erro(CadastroDeAssinantesErrorCodes.ContaDoAceiteInvalida, "A conta que confirma o aceite não foi identificada."));
        Result recusa = ConferirConfirmacao(emissor, codigoDaConta, revisaoInformada);
        if (recusa.IsFailure) return recusa;
        Aceite = Aceite.ConfirmadoPor(emissor, codigoDaConta, instante);
        VersaoDoCadastro++;
        return Result.Success();
    }

    /// <summary>
    /// Diz se a conta pode confirmar o aceite agora: a mesma conferência de situação, conta e pendência que
    /// <see cref="ConfirmarAceite"/> faz antes de olhar a revisão.
    /// </summary>
    public bool PodeConfirmarAceiteCom(string emissor, string codigoDaConta) =>
        RecusasDoAceite(emissor, codigoDaConta).Count == 0;

    /// <summary>Reconstrói o estado gravado, sem conferir de novo as regras de transição.</summary>
    public static PessoaCadastradaParaAssinar Reidratar(PessoaCadastradaGravada gravada)
    {
        ArgumentNullException.ThrowIfNull(gravada);
        PessoaCadastradaParaAssinar pessoa = Gravada(gravada);
        pessoa.ReaplicarCarimbos(gravada.Carimbos);
        return pessoa;
    }

    private Result ConferirConfirmacao(string emissor, string codigoDaConta, int revisaoInformada)
    {
        List<FieldError> recusas = RecusasDoAceite(emissor, codigoDaConta);
        if (recusas.Count > 0) return Result.ValidationFailure(recusas);
        return revisaoInformada == Aceite.RevisaoAtual
            ? Result.Success()
            : Result.Failure(Erro(CadastroDeAssinantesErrorCodes.RevisaoDoAceiteDivergente, "O aceite mudou desde que foi aberto; consulte-o de novo."));
    }

    private List<FieldError> RecusasDoAceite(string emissor, string codigoDaConta) =>
    [
        .. RecusaSe(!Ativa, CadastroDeAssinantesErrorCodes.AceiteDePessoaInativa, "O cadastro está inativo e não aceita confirmação."),
        .. RecusaSe(Aceite.ContaVinculada && !Aceite.VinculadoA(emissor, codigoDaConta), CadastroDeAssinantesErrorCodes.ContaDiferenteDaVinculada, "A conta autenticada não é a vinculada ao cadastro."),
        .. RecusaSe(Aceite.Vigente, CadastroDeAssinantesErrorCodes.AceiteSemPendencia, "Não há aceite pendente de confirmação."),
    ];

    private static bool ContaNaoIdentificada(string emissor, string codigoDaConta) =>
        string.IsNullOrWhiteSpace(emissor) || string.IsNullOrWhiteSpace(codigoDaConta);

    private static PessoaCadastradaParaAssinar Gravada(PessoaCadastradaGravada gravada) =>
        new()
        {
            Id = gravada.Id,
            Nome = gravada.Nome,
            Cpf = gravada.Cpf,
            Email = gravada.Email,
            Telefone = gravada.Telefone,
            UnidadeId = gravada.UnidadeId,
            Situacao = gravada.Situacao,
            ReferenciaDoConvite = gravada.ReferenciaDoConvite,
            Aceite = gravada.Aceite,
            VersaoDoCadastro = gravada.VersaoDoCadastro,
            AvisoDeAceiteEmAberto = gravada.AvisoDeAceiteEmAberto,
        };

    private void ReaplicarCarimbos(CarimbosDaPessoaGravada carimbos)
    {
        CreatedAt = carimbos.CriadaEm;
        UpdatedAt = carimbos.AtualizadaEm;
        CreatedBy = carimbos.CriadaPor;
        UpdatedBy = carimbos.AtualizadaPor;
    }

    private static PessoaCadastradaParaAssinar Novo(string nome, Cpf cpf, Email email, Telefone telefone, Guid unidadeId, Guid referenciaDoConvite) =>
        new()
        {
            Nome = nome,
            Cpf = cpf,
            Email = email,
            Telefone = telefone,
            UnidadeId = unidadeId,
            Situacao = SituacaoDoCadastroDeAssinante.Ativa,
            ReferenciaDoConvite = referenciaDoConvite,
            Aceite = AceiteDoPapelDeAssinante.Inicial(),
            VersaoDoCadastro = 1,
        };

    private FieldError? RecusaDaTransferencia(Guid unidadeDeDestinoId) =>
        RecusaDaUnidade(unidadeDeDestinoId, "unidadeDeDestinoId")
        ?? (unidadeDeDestinoId == UnidadeId
            ? new("unidadeDeDestinoId", Erro(CadastroDeAssinantesErrorCodes.UnidadeDeDestinoIgualAtual, "A unidade de destino deve ser diferente da atual."))
            : null);

    private void Aplicar(string nome, Email email, Telefone telefone)
    {
        if ((nome, email, telefone) == (Nome, Email, Telefone)) return;
        (Nome, Email, Telefone) = (nome, email, telefone);
        VersaoDoCadastro++;
    }
}
