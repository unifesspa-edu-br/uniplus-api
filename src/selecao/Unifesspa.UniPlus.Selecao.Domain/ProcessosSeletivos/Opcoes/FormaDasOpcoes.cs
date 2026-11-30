namespace Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Opcoes;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;

internal static class FormaDasOpcoes
{
    internal static OpcoesLidas Ler(string dadoCodigo, IReadOnlyList<OpcaoNoDocumento> opcoes)
    {
        List<OpcaoDoDado> adotadas = [];
        List<RecusaDeUmaParte> recusadas = [];
        foreach (OpcaoNoDocumento opcao in opcoes)
        {
            Result<OpcaoDoDado> criada = OpcaoDoDado.Criar(dadoCodigo, opcao.Codigo, opcao.Rotulo, opcao.PosicaoNoDocumento);
            recusadas.AddRange(criada.Errors.Select(erro => new RecusaDeUmaParte(opcao.PosicaoNoDocumento, opcao.Codigo, erro)));
            if (criada.IsSuccess) adotadas.Add(criada.Value!);
            else if (!criada.Errors.Any(RecusaDoCodigo))
                adotadas.Add(OpcaoDoDado.Criar(dadoCodigo, opcao.Codigo, "-", opcao.PosicaoNoDocumento).Value!);
        }
        return new(adotadas, recusadas);
    }

    internal static bool RecusaDoCodigo(FieldError erro) => erro.Error.Code == OpcoesDoDadoErrorCodes.CodigoInvalido;
}
