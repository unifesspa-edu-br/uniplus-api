namespace Unifesspa.UniPlus.Configuracao.Application.Commands.ModelosFormulario;

using Unifesspa.UniPlus.Configuracao.Domain.Entities;

/// <summary>
/// O que a edição considera no modelo gravado: o tipo de processo, que só é conferido quando muda, e os vínculos a
/// catálogo, que só são recusados quando novos. A criação não tem referência (<see cref="Nenhum"/>).
/// </summary>
internal sealed record ModeloGravado(string? TipoProcessoCodigo, VinculosDoModelo Vinculos)
{
    public static ModeloGravado Nenhum { get; } = new(null, VinculosDoModelo.Nenhum);

    public static ModeloGravado De(ModeloFormulario modelo)
    {
        ArgumentNullException.ThrowIfNull(modelo);
        return new(modelo.TipoProcessoCodigo, ConferenciaDoModelo.VinculosGravados(modelo.Conteudo));
    }
}
