namespace Unifesspa.UniPlus.Selecao.Application.Abstractions;

using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Formularios;

public abstract record ResultadoDaAvaliacaoDaConclusao
{
    private ResultadoDaAvaliacaoDaConclusao() { }

    public sealed record Concluida(ConclusaoDeFase Conclusao) : ResultadoDaAvaliacaoDaConclusao;

    public sealed record Pendente : ResultadoDaAvaliacaoDaConclusao
    {
        public IReadOnlyList<CodigoDoFormulario> CodigosQueFaltam { get; }

        public Pendente(IReadOnlyList<CodigoDoFormulario> codigosQueFaltam)
        {
            ArgumentNullException.ThrowIfNull(codigosQueFaltam);
            if (codigosQueFaltam.Count == 0)
                throw new ArgumentException("A lista de códigos que faltam não pode ser vazia.", nameof(codigosQueFaltam));
            CodigosQueFaltam = Array.AsReadOnly(codigosQueFaltam.ToArray());
        }
    }

    public sealed record NaoAplicavel : ResultadoDaAvaliacaoDaConclusao;

    public sealed record CumpridaSemRegistro(Guid VersaoConfiguracaoId, DateTimeOffset ConcluidaEm) : ResultadoDaAvaliacaoDaConclusao;
}
