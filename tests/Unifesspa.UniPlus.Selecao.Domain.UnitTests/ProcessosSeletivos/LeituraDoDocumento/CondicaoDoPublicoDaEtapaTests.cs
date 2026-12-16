namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Entradas;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static ConfiguracaoLidaDeTeste;

public sealed class CondicaoDoPublicoDaEtapaTests
{
    private static CondicaoSobreDadoNoDocumento Comparacao(string dado, string valor) => new(dado, "IGUAL", JsonSerializer.SerializeToElement(valor));

    private static ConfiguracaoLida Ler(IReadOnlyList<IReadOnlyList<CondicaoSobreDadoNoDocumento>>? condicao)
    {
        DeclaracoesDoDocumento documento = DocumentoComMotivos();
        documento = documento with { Etapas = [documento.Etapas[0] with { CondicaoDoPublico = condicao }] };
        CadastrosCitadosNoDocumento cadastros = CadastrosComDados();
        return ConfiguracaoLida.Ler(documento, cadastros, NumeroDaVersao, LimiteDeMunicipios);
    }

    private static CadastrosCitadosNoDocumento CadastrosComDados()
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
            Catalogo = origem.Catalogo with { DadosDoCandidato = DadosDoCatalogo() },
        };
    }

    private static Dictionary<string, DadoDoCandidatoCitado> DadosDoCatalogo() => new()
    {
        ["MODALIDADE"] = ColetaLidaDeTeste.Dado("MODALIDADE", TipoDoDado.Texto),
        ["COR_RACA"] = ColetaLidaDeTeste.Dado("COR_RACA", TipoDoDado.Texto),
    };

    [Fact]
    public void Ler_AlternativasECondicoes_LevaPredicadoADeclaracao()
    {
        ConfiguracaoLida lida = Ler([[Comparacao("MODALIDADE", "AC"), Comparacao("COR_RACA", "PARDA")], [Comparacao("MODALIDADE", "LB_PPI")]]);
        AvaliacaoDeclarada avaliacao = lida.Configuracao.Avaliacao;
        EtapaDeclarada etapa = EtapasDoProcesso.Das(avaliacao.Etapas, lida.Configuracao.Origem).Etapas.Single();
        etapa.CondicaoDoPublico!.Clausulas.Select(static clausula => clausula.Condicoes.Count).Should().Equal(2, 1);
    }

    [Fact]
    public void Ler_CondicaoAusente_RecusaSemDeclararPredicado()
    {
        ConfiguracaoLida lida = Ler(null);
        lida.Configuracao.Avaliacao.Etapas.Single().CondicaoDoPublico.Should().BeNull();
        lida.Configuracao.Origem.PartesRecusadas.Should().ContainSingle(parte => parte.Causa.Field == "/etapas/0/condicaoDoPublico"
            && parte.Causa.Error.Code == EtapaProcessoErrorCodes.CondicaoDoPublicoObrigatoria);
    }

    [Theory]
    [InlineData(false, "/etapas/0/condicaoDoPublico")]
    [InlineData(true, "/etapas/0/condicaoDoPublico/0")]
    public void Ler_ListaVazia_RecusaNoCaminho(bool alternativaVazia, string caminho)
    {
        ConfiguracaoLida lida = Ler(alternativaVazia ? [[]] : []);
        lida.Configuracao.Origem.PartesRecusadas.Should().ContainSingle(parte => parte.Causa.Field == caminho && parte.Causa.Error.Code == "ClausulaDnf.ClausulaVazia");
        lida.Configuracao.Origem.PartesRecusadas.Should().NotContain(parte => parte.Causa.Error.Code == EtapaProcessoErrorCodes.CondicaoDoPublicoObrigatoria);
        EtapasDoProcesso.Das(lida.Configuracao.Avaliacao.Etapas, lida.Configuracao.Origem).Etapas.Single().ParteRecusadaEm("condicaoDoPublico").Should().BeTrue();
    }

    [Fact]
    public void Declaracoes_CondicaoAusente_MantemUmaRecusaNoLugar()
    {
        ConfiguracaoDeclarada configuracao = Ler(null).Configuracao;
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem);
        IEnumerable<FieldError> recusas = CausasQueImpedemCongelar.Declaracoes(configuracao.Origem, cronograma, etapas);

        recusas.Should().ContainSingle(erro => erro.Field == "/etapas/0/condicaoDoPublico")
            .Which.Error.Code.Should().Be(EtapaProcessoErrorCodes.CondicaoDoPublicoObrigatoria);
    }

    [Fact]
    public void Declaracoes_CondicaoVazia_MantemUmaRecusaEspecifica()
    {
        ConfiguracaoLida lida = Ler([]);
        ConfiguracaoDeclarada configuracao = lida.Configuracao;
        CronogramaDoProcesso cronograma = CronogramaDoProcesso.Do(configuracao.Cronograma.CronogramaFases, configuracao.Origem);
        EtapasDoProcesso etapas = EtapasDoProcesso.Das(configuracao.Avaliacao.Etapas, configuracao.Origem);
        IEnumerable<FieldError> recusas = CausasQueImpedemCongelar.Declaracoes(configuracao.Origem, cronograma, etapas);

        recusas.Should().ContainSingle(erro => erro.Field == "/etapas/0/condicaoDoPublico")
            .Which.Error.Code.Should().Be("ClausulaDnf.ClausulaVazia");
    }

    [Fact]
    public void Ler_DadoInexistente_RecusaNoCaminho()
    {
        ConfiguracaoLida lida = Ler([[Comparacao("INEXISTENTE", "VALOR")]]);
        lida.Configuracao.Origem.PartesRecusadas.Should().Contain(parte => parte.Causa.Field == "/etapas/0/condicaoDoPublico/0/0/codigoDoDado");
    }
}
