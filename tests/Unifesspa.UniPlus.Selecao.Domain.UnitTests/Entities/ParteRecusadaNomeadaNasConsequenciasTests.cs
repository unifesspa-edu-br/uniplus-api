namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities;

using AwesomeAssertions;

using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Entities.ApoioDosFormulariosComConsequencia;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.FasesEEtapas.DeclaracoesAdotadasDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;

public sealed class ParteRecusadaNomeadaNasConsequenciasTests
{
    [Theory]
    [InlineData("banca_acrescimo_nao_oferecido")]
    [InlineData("banca_sem_modalidade_em_questao")]
    [InlineData("banca_retira_a_modalidade_sem_ampla_concorrencia")]
    public void Bancas_ListaDaFaseRecusada_NomeiaFase(string codigo)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        FaseCronograma fase = new ModeloDeFase("codigo-sentinela", 1) { Nome = "Avaliação" }.Adotada();
        ConfiguracaoDeclarada configuracao = Lida([fase], [], ComPartesRecusadas("fases[0].bancasRequeridas"), processo.Declaracao());
        ItemConformidade item = Item(configuracao, processo, codigo);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Avaliação\")").And.NotContain("codigo-sentinela");
    }

    [Theory]
    [InlineData("banca_acrescimo_nao_oferecido")]
    [InlineData("banca_sem_modalidade_em_questao")]
    [InlineData("banca_retira_a_modalidade_sem_ampla_concorrencia")]
    public void Bancas_ListaDaEtapaRecusada_NomeiaEtapa(string codigo)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        EtapaProcesso etapa = new ModeloDeEtapa("Redação").Adotada();
        ConfiguracaoDeclarada configuracao = Lida([], [etapa], ComPartesRecusadas("etapas[0].bancas"), processo.Declaracao());
        ItemConformidade item = Item(configuracao, processo, codigo);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(etapas com declaração recusada: \"Redação\")");
    }

    [Theory]
    [InlineData("formulario_consequencia_em_formulario_da_inscricao")]
    [InlineData("formulario_acrescimo_nao_oferecido")]
    [InlineData("formulario_sem_modalidade_em_questao")]
    [InlineData("formulario_retira_a_modalidade_sem_ampla_concorrencia")]
    public void Formularios_FaseRecusada_NomeiaPosicao(string codigo)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        ConfiguracaoDeclarada configuracao = Lida([], [], ComPartesRecusadas("fases"), processo.Declaracao());
        ItemConformidade item = Item(configuracao, processo, codigo);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)");
    }

    [Fact]
    public void Formularios_ListaDeFasesRecusada_NomeiaLista()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        OrigemNoDocumento origem = OrigemNoDocumento.SoComPartesRecusadas([new("fases", null, null, Causa("fases"))]);
        ConfiguracaoDeclarada configuracao = Lida([], [], origem, processo.Declaracao());
        ItemConformidade item = Item(configuracao, processo, "formulario_consequencia_em_formulario_da_inscricao");
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: lista de fases do documento)");
    }

    [Theory]
    [InlineData("fada", "banca_acrescimo_nao_oferecido")]
    [InlineData("distribuicaoVagas", "banca_sem_modalidade_em_questao")]
    [InlineData("documentosExigidos", "banca_retira_a_modalidade_sem_ampla_concorrencia")]
    [InlineData("documentosExigidos", "formulario_sem_modalidade_em_questao")]
    [InlineData("formularios", "formulario_consequencia_em_formulario_da_inscricao")]
    public void Item_OutraParteRecusada_NaoNomeiaFase(string recusada, string codigo)
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        ConfiguracaoDeclarada configuracao = Lida([.. processo.CronogramaFases], [.. processo.Etapas], ComPartesRecusadas(recusada), processo.Declaracao());
        ItemConformidade item = Item(configuracao, processo, codigo);
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Bancas_TipoDeFaseInexistente_NomeiaPosicao()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        IdentificacaoECronogramaLidos lidos = Ler(Documento(Fase(0, "chave-sentinela", "TIPO-SENTINELA")));
        ConfiguracaoDeclarada configuracao = Lida([], [], lidos.Origem, processo.Declaracao());
        ItemConformidade item = Item(configuracao, processo, "banca_acrescimo_nao_oferecido");
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)")
            .And.NotContain("TIPO-SENTINELA").And.NotContain("chave-sentinela");
    }

    [Fact]
    public void Prazo_FaseRecusada_NomeiaPosicao()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        processo.FormularioDe(PapelDoFormularioDeTeste.Inscricao)!.DeclararPrazoDeEnvio(new(DateTimeOffset.UnixEpoch, null));
        ConfiguracaoDeclarada configuracao = Lida([], [], ComPartesRecusadas("fases"), processo.Declaracao());
        ItemConformidade item = ItensDosFormularios.Avaliar(configuracao).Single(static item => item.Codigo == "formulario_prazo_de_envio_fora_da_fase");
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: fase na posição 1 da lista de fases do documento)");
    }

    [Fact]
    public void Bancas_FaseEOutraParteRecusadas_NomeiaSomenteFase()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.SemEfeitoNoResultado);
        FaseCronograma fase = new ModeloDeFase("codigo-sentinela", 1) { Nome = "Avaliação" }.Adotada();
        ConfiguracaoDeclarada configuracao = Lida([fase], [], ComPartesRecusadas("fases[0].bancasRequeridas", "fada"), processo.Declaracao());
        ItemConformidade item = Item(configuracao, processo, "banca_acrescimo_nao_oferecido");
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().EndWith("(fases com declaração recusada: \"Avaliação\")").And.NotContain("fada");
    }

    [Fact]
    public void Formulario_DefeitoProprio_NaoNomeiaFase()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Inscricao, ConsequenciaDoDescumprimento.EliminaDoProcesso);
        ItemConformidade item = Item(processo.Declaracao(), processo, "formulario_consequencia_em_formulario_da_inscricao");
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    [Fact]
    public void Prazo_JanelaInvertida_NaoNomeiaFase()
    {
        ProcessoSeletivo processo = ProcessoCom(PapelDoFormularioDeTeste.Habilitacao, null);
        Guid fase = AcrescentarFaseDaHabilitacao(processo);
        LigarFormularioAFase(processo, PapelDoFormularioDeTeste.Habilitacao, fase);
        processo.CronogramaFases.Single(f => f.Id == fase).RetificarPeriodo(DateTimeOffset.UnixEpoch.AddDays(2), DateTimeOffset.UnixEpoch);
        processo.FormularioDe(PapelDoFormularioDeTeste.Habilitacao)!.DeclararPrazoDeEnvio(new(DateTimeOffset.UnixEpoch, null));
        ItemConformidade item = ItensDosFormularios.Avaliar(processo.Declaracao()).Single(static item => item.Codigo == "formulario_prazo_de_envio_fora_da_fase");
        item.Ok.Should().BeFalse();
        item.Mensagem.Should().NotContain("com declaração recusada");
    }

    private static ItemConformidade Item(ConfiguracaoDeclarada configuracao, ProcessoSeletivo processo, string codigo) =>
        ItensDasConsequenciasDoDescumprimento.Avaliar(configuracao, Dados(processo)).Single(item => item.Codigo == codigo);
}
