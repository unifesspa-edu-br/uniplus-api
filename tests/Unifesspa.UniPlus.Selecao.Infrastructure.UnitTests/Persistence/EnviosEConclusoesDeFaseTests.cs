namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.CodigosDeContrato;
using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class EnviosEConclusoesDeFaseTests
{
    [Fact]
    public void Enviados_PreenchimentosDeOutrosMotivosSituacoesOuRecursos_SelecionaSomenteEnviosDeFormulario()
    {
        PreenchimentoDoFormularioRecord enviado = new() { Motivo = MotivoDoPreenchimento.Formulario, Situacao = SituacaoDoPreenchimento.Enviado };
        PreenchimentoDoFormularioRecord rascunho = new() { Motivo = MotivoDoPreenchimento.Formulario, Situacao = SituacaoDoPreenchimento.Rascunho };
        PreenchimentoDoFormularioRecord importacao = new() { Motivo = MotivoDoPreenchimento.Importacao, Situacao = SituacaoDoPreenchimento.Enviado };
        PreenchimentoDoFormularioRecord correcao = new() { Motivo = MotivoDoPreenchimento.CorrecaoPedida, Situacao = SituacaoDoPreenchimento.Enviado };
        PreenchimentoDoFormularioRecord recurso = new() { Motivo = MotivoDoPreenchimento.Formulario, Situacao = SituacaoDoPreenchimento.Enviado, RecursoId = Guid.NewGuid() };
        EnviosDeFormulario.Enviados(new[] { enviado, rascunho, importacao, correcao, recurso }.AsQueryable()).Should().Equal(enviado);
    }

    [Fact]
    public void Conclusao_Modelo_IdentificaInscricaoEFaseEProtegeDadosPessoais()
    {
        IEntityType entidade = ModeloDaSelecao.Entidade(typeof(ConclusaoDeFaseRecord));
        entidade.GetTableName().Should().Be("conclusoes_de_fase");
        entidade.FindPrimaryKey()!.Properties.Select(p => p.Name).Should().Equal("InscricaoId", "FaseChave");
        entidade.FindProperty("FaseChave")!.GetMaxLength().Should().Be(64);
        ClassificacaoDeProtecaoNoModelo.Resolver(entidade.FindProperty("ConcluidaEm")!).Should().Be(ClassificacaoDeProtecao.Pessoal);
    }

    [Theory]
    [InlineData(typeof(InscricaoRecord))]
    [InlineData(typeof(VersaoConfiguracao))]
    public void Conclusao_Relacionamento_NaoApagaEmCascata(Type principal)
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(typeof(ConclusaoDeFaseRecord)).GetForeignKeys()
            .Single(f => f.PrincipalEntityType.ClrType == principal);
        chave.DeleteBehavior.Should().Be(DeleteBehavior.NoAction);
    }

    [Fact]
    public void Conclusao_Origem_RestringeCodigosPermitidos() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(ConclusaoDeFaseRecord), "ck_conclusoes_de_fase_origem")
            .Should().Contain("'ENVIO'").And.Contain("'RETIFICACAO'");

    [Fact]
    public void Conclusao_VersaoDaConfiguracao_TemIndice() =>
        ModeloDaSelecao.Entidade(typeof(ConclusaoDeFaseRecord)).GetIndexes()
            .Should().Contain(i => i.Properties.Select(p => p.Name).SequenceEqual(new[] { "VersaoConfiguracaoId" }));

    [Theory]
    [InlineData(OrigemDaConclusaoDeFase.Envio, "'ENVIO'")]
    [InlineData(OrigemDaConclusaoDeFase.Retificacao, "'RETIFICACAO'")]
    public void Conclusao_Origem_GravaOCodigoDeContratoEComportaNaColuna(OrigemDaConclusaoDeFase origem, string codigoEsperado)
    {
        ArgumentNullException.ThrowIfNull(codigoEsperado);
        SqlDosCodigosDeContrato.Literal(origem).Should().Be(codigoEsperado);
        ModeloDaSelecao.Entidade(typeof(ConclusaoDeFaseRecord)).FindProperty("Origem")!.GetMaxLength()
            .Should().BeGreaterThanOrEqualTo(codigoEsperado.Length - 2);
    }

    [Fact]
    public void Conclusao_Classificacao_FaseEVersaoSaoDadosPessoais()
    {
        IEntityType entidade = ModeloDaSelecao.Entidade(typeof(ConclusaoDeFaseRecord));
        ClassificacaoDeProtecaoNoModelo.Resolver(entidade.FindProperty("FaseChave")!).Should().Be(ClassificacaoDeProtecao.Pessoal);
        ClassificacaoDeProtecaoNoModelo.Resolver(entidade.FindProperty("VersaoConfiguracaoId")!).Should().Be(ClassificacaoDeProtecao.Pessoal);
    }
}
