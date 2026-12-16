namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using static ConfiguracaoLidaDeTeste;

public sealed class CondicaoDoPublicoAdotadaTests
{
    [Fact]
    public void Ler_CondicaoDoPublico_AdotaNaEtapa()
    {
        DeclaracoesDoDocumento documento = DocumentoComMotivos();
        documento = documento with { Etapas = [documento.Etapas[0] with { CondicaoDoPublico = [[new CondicaoSobreDadoNoDocumento("COR_RACA", "IGUAL", JsonSerializer.SerializeToElement("PARDA"))]] }] };
        CadastrosCitadosNoDocumento cadastros = CadastrosComCorRaca();
        ConfiguracaoLida lida = ConfiguracaoLida.Ler(documento, cadastros, NumeroDaVersao, LimiteDeMunicipios);
        lida.Configuracao.Avaliacao.Etapas.Single().CondicaoDoPublico!.Clausulas.Single().Condicoes.Single().Dado.Should().Be("COR_RACA");
    }
    private static CadastrosCitadosNoDocumento CadastrosComCorRaca()
    {
        CadastrosCitadosNoDocumento origem = CadastrosDaConfiguracaoLida();
        return new(origem.LidoEm)
        {
            Unidades = origem.Unidades,
            TiposDeProcesso = origem.TiposDeProcesso,
            TiposFase = origem.TiposFase,
            CategoriasDeDocumento = origem.CategoriasDeDocumento,
            Localidades = origem.Localidades,
            TiposDeBanca = origem.TiposDeBanca,
            TiposDeEtapa = origem.TiposDeEtapa,
            Catalogo = origem.Catalogo with { DadosDoCandidato = new Dictionary<string, DadoDoCandidatoCitado> { ["COR_RACA"] = ColetaLidaDeTeste.Dado("COR_RACA", TipoDoDado.Texto) } },
        };
    }
}
