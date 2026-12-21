namespace Unifesspa.UniPlus.Selecao.Application.Services.InscricaoAdministrativa;

using Unifesspa.UniPlus.Authorization.Projecao;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Administrativos;

internal static class NomesOmitidosNaLeitura
{
    public static IReadOnlyCollection<string> De(DadosDaVersao dados, IPermissoesDaProjecao decisoes) =>
    [
        .. new[] { ConjuntoBasicoDaInscricao.Nome, ConjuntoBasicoDaInscricao.NomeSocial }
            .Where(codigo => !dados.Coletados.TryGetValue(codigo, out DadoDoProcesso? dado)
                || !decisoes.ItemSai(new ProtecaoDoDado(dado.Classificacao, dado.BaseLegal))),
    ];
}
