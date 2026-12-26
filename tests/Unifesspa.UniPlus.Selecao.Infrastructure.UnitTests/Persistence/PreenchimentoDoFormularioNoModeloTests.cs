namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using AwesomeAssertions;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence.Protecao;
using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.TestSupport;

public sealed class PreenchimentoDoFormularioNoModeloTests
{
    [Theory]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "preenchimentos_do_formulario")]
    [InlineData(typeof(CorrecaoPendenteRecord), "correcoes_pendentes_inscricao")]
    [InlineData(typeof(ApresentacaoDaCorrecaoPendente), "apresentacoes_correcao")]
    [InlineData(typeof(HistoricoDaResposta), "historicos_das_respostas")]
    [InlineData(typeof(HistoricoDoDocumento), "historicos_dos_documentos")]
    public void Tabela_Nova_TemNomeEColunasComentadas(Type tipo, string nome)
    {
        ArgumentNullException.ThrowIfNull(nome);
        IEntityType entidade = ModeloDaSelecao.Entidade(tipo);
        entidade.GetTableName().Should().Be(nome);
        entidade.GetComment().Should().NotBeNullOrWhiteSpace();
        nome.Length.Should().BeLessThanOrEqualTo(30);
        foreach (IProperty coluna in entidade.GetProperties())
        {
            coluna.GetComment().Should().NotBeNullOrWhiteSpace();
            coluna.GetColumnName().Length.Should().BeLessThanOrEqualTo(30);
            ClassificacaoDeProtecaoNoModelo.Resolver(coluna).Should().NotBeNull();
        }
    }

    [Theory]
    [InlineData(typeof(RespostaDaInscricaoRecord), "fk_respostas_da_inscricao_preenchimentos_do_formulario")]
    [InlineData(typeof(EnderecoDaInscricaoRecord), "fk_enderecos_da_inscricao_preenchimentos_do_formulario")]
    [InlineData(typeof(OcorrenciaDeGrupoDaInscricaoRecord), "fk_grupos_da_inscricao_preenchimentos_do_formulario")]
    [InlineData(typeof(CorrecaoPendenteRecord), "fk_correcoes_pendentes_inscricao_preenchimentos_do_formulario")]
    public void Preenchimento_Relacionamento_NaoApagaEmCascata(Type tipo, string nome)
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(tipo).GetForeignKeys()
            .Single(f => f.PrincipalEntityType.ClrType == typeof(PreenchimentoDoFormularioRecord));
        chave.GetConstraintName().Should().Be(nome);
        chave.DeleteBehavior.Should().Be(DeleteBehavior.NoAction);
        chave.Properties.Select(p => p.Name).Should().Equal("PreenchimentoId");
    }

    [Theory]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), typeof(InscricaoRecord), "fk_preenchimentos_do_formulario_inscricoes", "InscricaoId")]
    [InlineData(typeof(CorrecaoPendenteRecord), typeof(InscricaoRecord), "fk_correcoes_pendentes_inscricao_inscricoes", "InscricaoId")]
    [InlineData(typeof(ApresentacaoDaCorrecaoPendente), typeof(CorrecaoPendenteRecord), "fk_apresentacoes_correcao_correcoes_pendentes_inscricao", "CorrecaoPendenteId")]
    public void Relacionamento_DaTabelaNova_ApagaEmCascata(Type tipo, Type principal, string nome, string propriedade)
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(tipo).GetForeignKeys().Single(f => f.PrincipalEntityType.ClrType == principal);
        chave.GetConstraintName().Should().Be(nome);
        chave.DeleteBehavior.Should().Be(DeleteBehavior.Cascade);
        chave.Properties.Select(p => p.Name).Should().Equal(propriedade);
    }

    [Theory]
    [InlineData("respostas_da_inscricao", "ux_respostas_da_inscricao_valor", "inscricao_id,ocorrencia_id,codigo_do_dado,posicao,recurso_id")]
    [InlineData("enderecos_da_inscricao", "ux_enderecos_da_inscricao_dado", "inscricao_id,ocorrencia_id,codigo_do_dado,recurso_id")]
    [InlineData("preenchimentos_do_formulario", "ux_preenchimentos_do_formulario_formulario", "inscricao_id,formulario_codigo,recurso_id,convocacao_id")]
    [InlineData("preenchimentos_do_formulario", "ux_preenchimentos_do_formulario_inscricao_prazo", "inscricao_id,prazo_de_recurso_id")]
    [InlineData("correcoes_pendentes_inscricao", "ux_correcoes_pendentes_inscricao_preenchimento", "preenchimento_id")]
    [InlineData("apresentacoes_correcao", "ux_apresentacoes_correcao_exigencia_membro", "correcao_pendente_id,exigencia_id,membro_id")]
    public void Indice_DeIdentificacao_TemColunasEUnicidade(string tabela, string nome, string colunas)
    {
        ArgumentNullException.ThrowIfNull(colunas);
        IndiceDoModelo indice = ModeloDaSelecao.Indice(tabela, nome);
        indice.Unico.Should().BeTrue();
        indice.Colunas.Should().Equal(colunas.Split(','));
    }

    [Theory]
    [InlineData("respostas_da_inscricao", "ix_respostas_da_inscricao_preenchimento", "preenchimento_id")]
    [InlineData("enderecos_da_inscricao", "ix_enderecos_da_inscricao_preenchimento", "preenchimento_id")]
    [InlineData("grupos_da_inscricao", "ix_grupos_da_inscricao_preenchimento", "preenchimento_id")]
    [InlineData("preenchimentos_do_formulario", "ix_preenchimentos_do_formulario_inscricao", "inscricao_id")]
    [InlineData("preenchimentos_do_formulario", "ix_preenchimentos_do_formulario_prazo_de_recurso", "prazo_de_recurso_id")]
    public void Indice_DeConsulta_TemColuna(string tabela, string nome, string coluna) =>
        ModeloDaSelecao.Indice(tabela, nome).Colunas.Should().Equal(coluna);

    [Theory]
    [InlineData(typeof(RespostaDaInscricaoRecord), "PreenchimentoId", ClassificacaoDeProtecao.Interno)]
    [InlineData(typeof(RespostaDaInscricaoRecord), "RecursoId", ClassificacaoDeProtecao.Interno)]
    [InlineData(typeof(RespostaDaInscricaoRecord), "DataDeReferencia", ClassificacaoDeProtecao.Pessoal)]
    [InlineData(typeof(EnderecoDaInscricaoRecord), "PreenchimentoId", ClassificacaoDeProtecao.Interno)]
    [InlineData(typeof(EnderecoDaInscricaoRecord), "RecursoId", ClassificacaoDeProtecao.Interno)]
    [InlineData(typeof(OcorrenciaDeGrupoDaInscricaoRecord), "PreenchimentoId", ClassificacaoDeProtecao.Interno)]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "PrazoDeRecursoId", ClassificacaoDeProtecao.Interno)]
    [InlineData(typeof(CorrecaoPendenteRecord), "ConteudoCifrado", ClassificacaoDeProtecao.Sensivel)]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ConvocacaoId", ClassificacaoDeProtecao.Interno)]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ModalidadeCodigo", ClassificacaoDeProtecao.Sensivel)]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ModalidadeNome", ClassificacaoDeProtecao.Sensivel)]
    [InlineData(typeof(ComprovanteInscricao), "ModalidadeCodigo", ClassificacaoDeProtecao.Sensivel)]
    [InlineData(typeof(ComprovanteInscricao), "ModalidadeNome", ClassificacaoDeProtecao.Sensivel)]
    public void Coluna_Nova_TemComentarioEClassificacao(Type tipo, string nome, ClassificacaoDeProtecao classificacao)
    {
        IProperty coluna = ModeloDaSelecao.Propriedade(tipo, nome);
        coluna.GetComment().Should().NotBeNullOrWhiteSpace();
        coluna.GetColumnName().Length.Should().BeLessThanOrEqualTo(30);
        ClassificacaoDeProtecaoNoModelo.Resolver(coluna).Should().Be(classificacao);
    }

    [Theory]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ck_preenchimentos_do_formulario_formulario_do_motivo")]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ck_preenchimentos_do_formulario_formulario_codigo_formato")]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ck_preenchimentos_do_formulario_motivo")]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ck_preenchimentos_do_formulario_situacao")]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ck_preenchimentos_do_formulario_envio")]
    [InlineData(typeof(RespostaDaInscricaoRecord), "ck_respostas_da_inscricao_data_de_referencia")]
    [InlineData(typeof(ApresentacaoDaCorrecaoPendente), "ck_apresentacoes_correcao_nome_do_documento_preenchido")]
    public void Restricao_DaTabela_TemNomeESql(Type tipo, string nome)
    {
        ArgumentNullException.ThrowIfNull(nome);
        nome.Length.Should().BeLessThanOrEqualTo(63);
        ModeloDaSelecao.SqlDaRestricao(tipo, nome).Should().NotBeNullOrWhiteSpace();
    }
    [Theory]
    [InlineData(typeof(RespostaDaInscricaoRecord), "ux_respostas_da_inscricao_valor")]
    [InlineData(typeof(EnderecoDaInscricaoRecord), "ux_enderecos_da_inscricao_dado")]
    [InlineData(typeof(PreenchimentoDoFormularioRecord), "ux_preenchimentos_do_formulario_formulario")]
    [InlineData(typeof(ApresentacaoDaCorrecaoPendente), "ux_apresentacoes_correcao_exigencia_membro")]
    public void Indice_Unico_TrataNulosComoIguais(Type tipo, string nome)
    {
        IIndex indice = ModeloDaSelecao.Entidade(tipo).GetIndexes().Single(i => i.GetDatabaseName() == nome);
        indice.FindAnnotation("Npgsql:NullsDistinct")!.Value.Should().Be(false);
    }

    [Fact]
    public void Indice_DoFormulario_SelecionaSomenteFormulario() =>
        ModeloDaSelecao.Indice("preenchimentos_do_formulario", "ux_preenchimentos_do_formulario_formulario")
            .Filtro.Should().Be("motivo = 'FORMULARIO'");

    [Fact(DisplayName = "O preenchimento de recurso tem o recurso e o prazo, um por inscrição em cada prazo")]
    public void Preenchimento_DoRecurso_TemRecursoEPrazo()
    {
        ModeloDaSelecao.SqlDaRestricao(typeof(PreenchimentoDoFormularioRecord), "ck_preenchimentos_do_formulario_recurso_e_prazo")
            .Should().Be("motivo <> 'FORMULARIO' OR (recurso_id IS NULL) = (prazo_de_recurso_id IS NULL)");
        ModeloDaSelecao.Indice("preenchimentos_do_formulario", "ux_preenchimentos_do_formulario_inscricao_prazo")
            .Filtro.Should().Be("prazo_de_recurso_id IS NOT NULL");
    }

    [Fact(DisplayName = "O prazo de recurso com preenchimento não pode ser apagado")]
    public void Preenchimento_PrazoDeRecurso_NaoApagaOPrazo()
    {
        IForeignKey chave = ModeloDaSelecao.Entidade(typeof(PreenchimentoDoFormularioRecord)).GetForeignKeys()
            .Single(static f => f.PrincipalEntityType.ClrType == typeof(PrazoDeRecurso));

        chave.GetConstraintName().Should().Be("fk_preenchimentos_do_formulario_prazos_de_recurso");
        chave.DeleteBehavior.Should().Be(DeleteBehavior.Restrict);
    }

    [Fact]
    public void DataDeReferencia_Informada_AdmiteSomenteRespostaCalculada() =>
        ModeloDaSelecao.SqlDaRestricao(typeof(RespostaDaInscricaoRecord), "ck_respostas_da_inscricao_data_de_referencia")
            .Should().Be("data_de_referencia IS NULL OR origem = 'CALCULADA'");

}
