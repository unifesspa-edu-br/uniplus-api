namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

/// <summary>Os assinantes de uma fase não adotada, com sua posição e chave no documento.</summary>
public sealed record AssinantesDeFaseNaoAdotada(int PosicaoNoDocumento, string Chave, IReadOnlyList<string> Codigos)
{
    public override string ToString() => nameof(AssinantesDeFaseNaoAdotada);

    internal static AssinantesDeFaseNaoAdotada De(FaseLida fase) => new(fase.PosicaoNoDocumento, fase.Chave, fase.AssinantesNoDocumento!);
}
