namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using AwesomeAssertions;

using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

public sealed class ModalidadesDasBancasIncluidasTests
{
    [Fact]
    public void NasInclusoes_FaseNovaComBancas_CitaModalidadesSemRepeticao()
    {
        FaseNoDocumento fase = Fase("nova", Banca("primeira", "TIPO", "CATEGORIA", "AC"), Banca("segunda", "TIPO", "CATEGORIA", "AC", "RESERVA"));

        CodigosCitadosNoDocumento.NasInclusoes(Documento(fase), Configuracao()).Modalidades.Should().Equal("AC", "RESERVA");
    }

    [Fact]
    public void NasInclusoes_EtapaNovaComBanca_CitaModalidade()
    {
        DeclaracoesDoDocumento documento = Documento() with { Etapas = [Etapa("nova", Banca("banca", "TIPO", "CATEGORIA", "AC"))] };

        CodigosCitadosNoDocumento.NasInclusoes(documento, Configuracao()).Modalidades.Should().Equal("AC");
    }

    [Fact]
    public void NasInclusoes_BancaNovaEmFaseExistente_CitaModalidade()
    {
        ConfiguracaoDeclarada configuracao = Configuracao();
        string chave = configuracao.Cronograma.CronogramaFases.Single().Chave.Valor;
        FaseNoDocumento fase = Fase(chave, Banca("banca_nova", "TIPO", "CATEGORIA", "AC"));

        CodigosCitadosNoDocumento.NasInclusoes(Documento(fase), configuracao).Modalidades.Should().Equal("AC");
    }

    [Fact]
    public void NasInclusoes_FaseExistenteSemBancaNova_NaoCitaModalidades()
    {
        ConfiguracaoDeclarada configuracao = Configuracao();
        string chave = configuracao.Cronograma.CronogramaFases.Single().Chave.Valor;

        CodigosCitadosNoDocumento.NasInclusoes(Documento(Fase(chave)), configuracao).Modalidades.Should().BeEmpty();
    }

    [Fact]
    public void NasInclusoes_BancasEmFaseEEtapaNovas_PreservaTiposECategoriasCitados()
    {
        DeclaracoesDoDocumento documento = Documento(Fase("nova", Banca("banca_fase", "TIPO_FASE", "CATEGORIA_FASE", "AC"))) with
        { Etapas = [Etapa("nova", Banca("banca_etapa", "TIPO_ETAPA", "CATEGORIA_ETAPA", "AC"))] };

        CodigosCitadosPorCadastro citados = CodigosCitadosNoDocumento.NasInclusoes(documento, Configuracao());
        citados.TiposDeBanca.Should().Equal("TIPO_FASE", "TIPO_ETAPA");
        citados.CategoriasDeDocumento.Should().Equal("CATEGORIA_FASE");
    }

    [Fact]
    public void NasInclusoes_BancaMantida_CitaModalidades()
    {
        ConfiguracaoDeclarada configuracao = Configuracao();
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.Single();
        string banca = fase.BancasRequeridas.First().Chave.Valor;
        CodigosCitadosNoDocumento.NasInclusoes(Documento(Fase(fase.Chave.Valor, Banca(banca, "TIPO", "CATEGORIA", "AC"))), configuracao)
            .Modalidades.Should().Equal("AC");
    }

    private static ConfiguracaoDeclarada Configuracao() => PublicacaoDeTeste.NovoProcessoConforme().Declaracao();

    private static DeclaracoesDoDocumento Documento(params FaseNoDocumento[] fases) => new(new(null, null, null, null, null, null, null), fases);

    private static FaseNoDocumento Fase(string chave, params BancaNoDocumento[] bancas) =>
        new(0, chave, new("FASE", null), new(null, null), new([], null, null), bancas, null);

    private static EtapaNoDocumento Etapa(string chave, params BancaNoDocumento[] bancas) =>
        new(0, chave, new(null, "ETAPA", null, null, null, null), new(null, null, null, null, [], []), new(null, null), bancas);

    private static BancaNoDocumento Banca(string chave, string tipo, string categoria, params string[] modalidades) =>
        new(0, chave, tipo, [categoria], null, ModalidadesDaConvocacao: modalidades);
}
