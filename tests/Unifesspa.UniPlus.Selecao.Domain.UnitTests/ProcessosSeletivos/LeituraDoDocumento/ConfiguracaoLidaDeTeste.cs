namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

/// <summary>O documento inteiro e os cadastros que os testes da montagem da configuração lida usam: duas fases, uma etapa e um catálogo com um motivo ativo e outro desativado.</summary>
internal static class ConfiguracaoLidaDeTeste
{
    internal const string Tipo = "ISENCAO_DA_TAXA";
    internal const string Ativo = "DOCUMENTO_LEGIVEL";
    internal const string Desativado = "RENDA_COMPROVADA";
    internal const int NumeroDaVersao = 1;
    internal const int LimiteDeMunicipios = 100;

    internal static CadastrosCitadosNoDocumento CadastrosDaConfiguracaoLida()
    {
        CadastrosCitadosNoDocumento dasFases = DocumentoLidoDeTeste.Cadastros();
        return MontarCadastros(dasFases, CadastrosDasEtapas());
    }

    private static CadastrosCitadosNoDocumento MontarCadastros(CadastrosCitadosNoDocumento dasFases, CadastrosCitadosNoDocumento dasEtapas) =>
        new(LidoEm, Motivos())
        {
            VagasEExigencias = dasFases.VagasEExigencias,
            Unidades = dasFases.Unidades,
            TiposDeProcesso = dasFases.TiposDeProcesso,
            TiposFase = dasFases.TiposFase,
            CategoriasDeDocumento = dasFases.CategoriasDeDocumento,
            Localidades = dasFases.Localidades,
            TiposDeBanca = dasEtapas.TiposDeBanca,
            TiposDeEtapa = dasEtapas.TiposDeEtapa,
            Catalogo = dasEtapas.Catalogo,
        };

    internal static DeclaracoesDoDocumento DocumentoComMotivos(params MotivoNoDocumento[] motivos) => new(Identificacao(), [Fase(0, "inscricao", "INSCRICAO"), Fase(1, "resultado", "RESULTADO")])
    {
        Etapas = [Etapa(0, "prova_objetiva", fase: "resultado")],
        MotivosDeDecisao = motivos,
    };

    internal static ConfiguracaoLida LerConfiguracao(DeclaracoesDoDocumento declaracoes) =>
        ConfiguracaoLida.Ler(declaracoes, CadastrosDaConfiguracaoLida(), NumeroDaVersao, LimiteDeMunicipios);

    internal static MotivoNoDocumento NaFase(int posicao, string chave = "inscricao", string? codigo = Ativo, string? tipo = Tipo) =>
        new(posicao, chave, null, tipo, codigo, null);

    internal static MotivoNoDocumento NaEtapa(int posicao, string chave = "prova_objetiva", string? codigo = Ativo) =>
        new(posicao, null, chave, Tipo, codigo, "Justificativa digitada");

    internal static (string? Ponteiro, string Codigo)[] PartesRecusadas(ConfiguracaoLida lida) =>
        [.. lida.Configuracao.Origem.PartesRecusadas.Select(static parte => (parte.Causa.Field, parte.Causa.Error.Code))];

    private static Dictionary<(string TipoDeDecisao, string Codigo), MotivoDoCatalogoCitado> Motivos() => new()
    {
        [(Tipo, Ativo)] = new(Guid.CreateVersion7(), TipoMotivoDeDecisao.IsencaoDaTaxa, Ativo, "Descrição de teste", "CADUNICO", SentidoDoMotivo.Favoravel, true),
        [(Tipo, Desativado)] = new(Guid.CreateVersion7(), TipoMotivoDeDecisao.IsencaoDaTaxa, Desativado, "Outra descrição de teste", "CADUNICO", SentidoDoMotivo.Desfavoravel, false),
    };
}
