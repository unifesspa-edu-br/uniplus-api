namespace Unifesspa.UniPlus.Ingresso.Domain.ValueObjects;

public sealed record ModalidadeDaConvocacao
{
    public const int TamanhoMaximoDoCodigo = 60;
    public const int TamanhoMaximoDoNome = 200;

    public string Codigo { get; private set; } = string.Empty;
    public string Nome { get; private set; } = string.Empty;

    private ModalidadeDaConvocacao() { }

    public ModalidadeDaConvocacao(string codigo, string nome)
    {
        if (string.IsNullOrWhiteSpace(codigo) || codigo.Length > TamanhoMaximoDoCodigo)
        {
            throw new ArgumentException("O código da modalidade é obrigatório e deve ter até 60 caracteres.", nameof(codigo));
        }

        if (string.IsNullOrWhiteSpace(nome) || nome.Length > TamanhoMaximoDoNome)
        {
            throw new ArgumentException("O nome da modalidade é obrigatório e deve ter até 200 caracteres.", nameof(nome));
        }

        Codigo = codigo;
        Nome = nome;
    }

    internal ModalidadeDaConvocacao ParaNovoDono() => new(Codigo, Nome);
}
