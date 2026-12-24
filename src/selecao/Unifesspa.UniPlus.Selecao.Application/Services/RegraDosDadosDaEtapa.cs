namespace Unifesspa.UniPlus.Selecao.Application.Services;

using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.Services;

/// <summary>Monta, só com o que a versão publicada guarda, a regra que diz quais documentos e dados uma etapa analisa.</summary>
internal static class RegraDosDadosDaEtapa
{
    internal static DadosQueAEtapaAnalisa Da(ConfiguracaoVigente versao, EtapaProcesso etapa, ExigenciasDaBanca exigencias) =>
        new(etapa.CondicaoDoPublico, exigencias, versao.Configuracao,
            ProtecaoVigenteDasExigenciasDoProcesso.ClassificacaoDosDerivados(versao.DadosDerivados), new(Origens(versao), etapa));

    private static OrigensDoDadoNaConfiguracaoPublicada Origens(ConfiguracaoVigente versao)
    {
        DadosDeCatalogoDaConfiguracaoPublicada dados = versao.Lida.DadosDeCatalogo;
        return new(versao.Configuracao,
            (dados.MetadadosDadosCongelados ?? new Dictionary<string, MetadadoDadoCongelado>())
                .ToDictionary(static dado => dado.Key, static dado => dado.Value.PontoResolucao, StringComparer.Ordinal),
            dados.AgregadosDosGrupos ?? []);
    }
}
