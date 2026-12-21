namespace Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;
using Unifesspa.UniPlus.Selecao.Domain.Services;

internal static class NomesOmitidosNaLeitura
{
    public static IReadOnlyCollection<string> De(DadosDaVersao dados, IPermissoesDaProjecao decisoes) =>
    [
        .. PreferenciaDoNome.CodigosDosNomes
            .Where(codigo => !dados.Coletados.TryGetValue(codigo, out DadoDoProcesso? dado)
                || !decisoes.ItemSai(new ProtecaoDoDado(dado.Classificacao, dado.BaseLegal))),
    ];
}
