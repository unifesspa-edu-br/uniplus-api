namespace Unifesspa.UniPlus.Selecao.Domain.Entities;

using Unifesspa.UniPlus.Kernel.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

/// <summary>
/// O erro que um integrante da banca aponta por escrito num cálculo da classificação, sobre o cálculo inteiro ou sobre uma pessoa num
/// curso. Nunca é alterado.
/// </summary>
public sealed class ErroApontadoNoCalculo : IForensicEntity
{
    public Guid Id { get; private init; } = Guid.CreateVersion7();
    public Guid ProcessoSeletivoId { get; private init; }
    public Guid BancaId { get; private init; }
    public Guid CalculoId { get; private init; }
    public string ItemDoEdital { get; private init; } = null!;
    public int CicloDoItem { get; private init; }

    /// <summary>Nula, como o curso, quando o erro é do cálculo inteiro.</summary>
    public Guid? InscricaoId { get; private init; }

    public Guid? OfertaCursoOrigemId { get; private init; }
    public TextoSensivelCifrado TextoDoErro { get; private init; } = null!;
    public string ApontadoPorConta { get; private init; } = null!;
    public string? ApontadoPorNome { get; private init; }
    public DateTimeOffset ApontadoEm { get; private init; }

    // Construtor de materialização do EF Core.
    private ErroApontadoNoCalculo()
    {
    }

    /// <param name="calculo">O cálculo apontado, com as participações da pessoa carregadas.</param>
    /// <param name="pessoa">Nula quando o erro é do cálculo inteiro.</param>
    /// <exception cref="ArgumentException">A pessoa não participa do cálculo naquele curso.</exception>
    public static ErroApontadoNoCalculo Registrar(
        CalculoDaClassificacao calculo, Guid bancaId, PessoaNoCurso? pessoa, TextoSensivelCifrado textoDoErro, AutoriaDoRegistro autoria)
    {
        ArgumentNullException.ThrowIfNull(calculo);
        ArgumentOutOfRangeException.ThrowIfEqual(bancaId, Guid.Empty);
        ArgumentNullException.ThrowIfNull(textoDoErro);
        ArgumentNullException.ThrowIfNull(autoria);
        ArgumentOutOfRangeException.ThrowIfEqual(autoria.RegistradoEm, default, nameof(autoria));
        if (pessoa is not null && !calculo.Participa(pessoa))
            throw new ArgumentException("A pessoa não participa do cálculo naquele curso.", nameof(pessoa));
        return new(calculo, bancaId, pessoa, textoDoErro, autoria);
    }

    private ErroApontadoNoCalculo(
        CalculoDaClassificacao calculo, Guid bancaId, PessoaNoCurso? pessoa, TextoSensivelCifrado textoDoErro, AutoriaDoRegistro autoria)
    {
        (ProcessoSeletivoId, BancaId) = (calculo.ProcessoSeletivoId, bancaId);
        (CalculoId, ItemDoEdital, CicloDoItem) = (calculo.Id, calculo.ItemDoEdital, calculo.CicloDoItem);
        (InscricaoId, OfertaCursoOrigemId) = (pessoa?.InscricaoId, pessoa?.OfertaCursoOrigemId);
        TextoDoErro = textoDoErro;
        (ApontadoPorConta, ApontadoPorNome, ApontadoEm) = (autoria.RegistradoPor, autoria.RegistradoPorNome, autoria.RegistradoEm);
    }
}
