namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;

using Unifesspa.UniPlus.Selecao.Domain.Entities;

/// <summary>O parecer que vale sobre o cadastro, com o conteúdo decifrado.</summary>
public sealed record ParecerVigente(ParecerDaBanca Registro, ParecerEmClaro EmClaro)
{
    /// <summary>
    /// Se registrar o parecer novo repetiria este. Um envio novo lido faz o parecer ser outro, ainda que o conteúdo seja o mesmo.
    /// </summary>
    public bool Repete(ParecerEmClaro novo, IReadOnlyList<Guid> comprovantesLidos) =>
        Registro.LeuOsComprovantes(comprovantesLidos) && EmClaro.TemOMesmoConteudoQue(novo);

    public override string ToString() => nameof(ParecerVigente);
}
