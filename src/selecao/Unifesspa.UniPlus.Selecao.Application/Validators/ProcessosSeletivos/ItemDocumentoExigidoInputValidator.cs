namespace Unifesspa.UniPlus.Selecao.Application.Validators.ProcessosSeletivos;

using Commands.ProcessosSeletivos;

using FluentValidation;

using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Regras.Enums;

/// <summary>Validação de forma de uma regra de documento (<see cref="ItemDocumentoExigidoInput"/>).</summary>
/// <remarks>
/// A aplicabilidade, a consequência do indeferimento, o tamanho máximo e a coerência entre geral e condição têm
/// equivalente incondicional em <c>DocumentoExigido.ValidarFormaBasica</c> (ADR-0125), que acumula; mantê-las aqui
/// faria o FluentValidation (que roda antes do handler) bloquear no primeiro erro e tornaria a acumulação do
/// domínio inatingível. O mesmo vale para a forma das bases legais, que o domínio acumula, e para o tipo de documento e a
/// fase informados, recusados como obrigatórios na escrita das regras.
/// </remarks>
public sealed class ItemDocumentoExigidoInputValidator : AbstractValidator<ItemDocumentoExigidoInput>
{
    public ItemDocumentoExigidoInputValidator()
    {
        RegrasDosObjetosAninhados();
    }

    private void RegrasDosObjetosAninhados()
    {
        RuleForEach(i => i.Aplicabilidade!.Condicoes)
            .SetValidator(new CondicaoGatilhoInputValidator())
            .When(static i => i.Aplicabilidade?.Condicoes is not null);
        RuleForEach(i => i.Indeferimento!.BasesLegais)
            .NotNull()
            .WithMessage("Item de base legal não pode ser nulo.")
            .SetValidator(new BaseLegalInputValidator())
            .When(static i => i.Indeferimento?.BasesLegais is not null);
    }
}

/// <summary>
/// Forma de uma condição do gatilho: cláusula informada, dado, operador do catálogo e valor. A cláusula negativa é recusada
/// por <c>CondicaoGatilho.Criar</c>, e não aqui, para que a regra tenha uma só fonte.
/// </summary>
public sealed class CondicaoGatilhoInputValidator : AbstractValidator<CondicaoGatilhoInput>
{
    private static readonly string CodigosDosOperadores = string.Join(", ", CatalogoDe<Operador>.Todos().Select(static c => c.Codigo));

    public CondicaoGatilhoInputValidator()
    {
        RuleFor(c => c.Clausula).NotNull().WithMessage("Informe a cláusula da condição.");
        RuleFor(c => c.Dado).NotEmpty().WithMessage("O dado da condição é obrigatório.");
        RuleFor(c => c.Operador)
            .Must(static codigo => CatalogoDe<Operador>.TentarObter(codigo, out _))
            .WithMessage($"Operador deve ser um de: {CodigosDosOperadores}.");
        RuleFor(c => c.Valor).NotEmpty().WithMessage("O valor da condição é obrigatório.");
    }
}

/// <summary>
/// Forma de uma base legal da exigência: só o teto de tamanho, que espelha o mapeamento de
/// <c>DocumentoExigidoBaseLegal</c> — sem ele, um texto longo demais passaria e só falharia ao gravar (500).
/// </summary>
public sealed class BaseLegalInputValidator : AbstractValidator<BaseLegalInput>
{
    private const int ReferenciaMaxLength = 500;
    private const int ObservacaoMaxLength = 1000;

    public BaseLegalInputValidator()
    {
        RuleFor(b => b.Referencia)
            .MaximumLength(ReferenciaMaxLength)
            .WithMessage($"A referência da base legal deve ter no máximo {ReferenciaMaxLength} caracteres.");
        RuleFor(b => b.Observacao)
            .MaximumLength(ObservacaoMaxLength)
            .When(b => b.Observacao is not null)
            .WithMessage($"A observação da base legal deve ter no máximo {ObservacaoMaxLength} caracteres.");
    }
}
