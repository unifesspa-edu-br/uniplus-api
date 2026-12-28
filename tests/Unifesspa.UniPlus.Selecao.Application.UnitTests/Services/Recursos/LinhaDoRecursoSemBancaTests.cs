namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class LinhaDoRecursoSemBancaTests
{
    [Theory(DisplayName = "As ações correspondem às opções disponíveis")]
    [InlineData(false, false, 0)]
    [InlineData(true, false, 1)]
    [InlineData(false, true, 1)]
    [InlineData(true, true, 2)]
    public void Montar_OpcoesDeAcao_DevolveAsAcoes(bool encaminhar, bool indicar, int quantidade)
    {
        DadosDaLinhaDoRecurso dados = Dados() with { Opcoes = new(QuemEscolheABancaDoRecurso.Sistema, encaminhar, indicar, new HashSet<Guid>()) };
        IReadOnlyList<string> acoes = LinhaDoRecursoSemBanca.Montar(dados).Acoes;
        acoes.Should().HaveCount(quantidade);
        acoes.Contains("ENCAMINHAR").Should().Be(encaminhar);
        acoes.Contains("INDICAR_BANCA").Should().Be(indicar);
    }

    [Fact(DisplayName = "Dados ausentes não aparecem na resposta fora de chamada")]
    public void Montar_ForaDeChamada_OmiteDadosAusentes()
    {
        RecursoSemBancaDto linha = LinhaDoRecursoSemBanca.Montar(Dados());
        string json = JsonSerializer.Serialize(linha);
        json.Should().NotContain("\"Nome\"").And.NotContain("\"Modalidade\"").And.NotContain("\"Chamada\"");
        json.Should().NotContain("\"EtapaNome\"").And.NotContain("\"QuemEscolheABanca\"").And.NotContain("\"BancaDoParecer\"");
        linha.Acoes.Should().BeEmpty();
    }

    [Theory(DisplayName = "Os períodos aparecem somente quando a banca pode receber")]
    [InlineData(false)]
    [InlineData(true)]
    public void Montar_BancaSemCadastro_RespeitaDisponibilidade(bool podeReceber)
    {
        BancaDeclarada banca = new(0, 2, TiposDeBancaCopiadosDeTeste.DeRecursos(), BancasDeTeste.Regra()) { Id = Guid.NewGuid() };
        HashSet<Guid> disponiveis = podeReceber ? [banca.Id] : [];
        DadosDaLinhaDoRecurso dados = Dados() with { BancasForaDeChamada = [banca], Opcoes = new(null, false, false, disponiveis) };
        BancaParaORecursoDto resultado = LinhaDoRecursoSemBanca.Montar(dados).Bancas.Should().ContainSingle().Subject;
        resultado.Numero.Should().Be(2);
        resultado.Nome.Should().BeNull();
        resultado.PodeReceber.Should().Be(podeReceber);
        if (podeReceber) resultado.PeriodosDeTrabalho.Should().BeEmpty();
        else
        {
            resultado.PeriodosDeTrabalho.Should().BeNull();
            JsonSerializer.Serialize(resultado).Should().NotContain("\"PeriodosDeTrabalho\"");
        }
    }

    [Fact(DisplayName = "Sem saber quem escolhe, não há ação disponível")]
    public void Montar_EscolhaDesconhecida_OmiteEscolhaEAcoes()
    {
        DadosDaLinhaDoRecurso dados = Dados() with { Opcoes = new(null, true, true, new HashSet<Guid>()) };
        RecursoSemBancaDto linha = LinhaDoRecursoSemBanca.Montar(dados);
        linha.QuemEscolheABanca.Should().BeNull();
        linha.Acoes.Should().BeEmpty();
    }

    [Fact(DisplayName = "A impressão não expõe os dados da inscrição")]
    public void ToString_ComDadosDaInscricao_NaoExibeConteudo()
    {
        DadosDaLinhaDoRecurso dados = Dados() with { Nome = "Nome fictício", NumeroInscricao = "inscricao-ficticia" };
        RecursoSemBancaDto linha = LinhaDoRecursoSemBanca.Montar(dados);
        linha.ToString().Should().NotContain("Nome fictício").And.NotContain(dados.NumeroInscricao);
        dados.ToString().Should().NotContain("Nome fictício").And.NotContain(dados.NumeroInscricao);
    }

    [Theory(DisplayName = "A banca do parecer aparece somente quando não é dedicada")]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Montar_BancasDaChamada_ExibeParecerQuandoConhecido(bool dedicada, bool temParecer)
    {
        BancaDeclarada banca = new(0, 1, dedicada ? TiposDeBancaCopiadosDeTeste.DeRecursos()
            : TiposDeBancaCopiadosDeTeste.Avaliadora(), BancasDeTeste.Regra()) { Id = Guid.NewGuid() };
        DadosDaLinhaDoRecurso dados = DadosDaChamada(banca) with { BancaDoParecerId = temParecer ? banca.Id : null };
        RecursoSemBancaDto linha = LinhaDoRecursoSemBanca.Montar(dados);
        (linha.BancaDoParecer is not null).Should().Be(!dedicada && temParecer);
        linha.Chamada.Should().NotBeNull();
        linha.Modalidade.Should().NotBeNull();
    }

    private static DadosDaLinhaDoRecurso DadosDaChamada(BancaDeclarada banca)
    {
        DadosDaLinhaDoRecurso dados = Dados();
        BancasDoRecurso bancas = new(Guid.NewGuid(), [banca], new HashSet<Guid> { banca.Id }, null)
        {
            Configuracao = new HabilitacaoComRecursoDeTeste().Publicar(),
            GrupoDeVagasDaConvocacao = new GrupoDeVagasDeOrigemView(Guid.NewGuid(), "MODALIDADE", "Modalidade"),
        };
        return dados with { Recurso = dados.Recurso with { ChamadaId = Guid.NewGuid() }, BancasDaChamada = bancas, NumeroChamada = 1 };
    }

    private static DadosDaLinhaDoRecurso Dados()
    {
        Guid fase = Guid.NewGuid();
        return new()
        {
            ProcessoId = Guid.NewGuid(), NumeroInscricao = "inscricao-ficticia",
            Recurso = new RecursoQueAguardaBanca { JulgamentoId = Guid.NewGuid(), InscricaoId = Guid.NewGuid(),
                ChamadaId = null, TipoFaseOrigemId = fase, EtapaProcessoId = null,
                TipoDeDecisao = TipoMotivoDeDecisao.Classificacao, ApresentadoEm = DateTimeOffset.UnixEpoch },
            Lugar = new(LugarDaDecisao.DaFase(fase), new UnidadeDaFase(Guid.NewGuid(), Guid.NewGuid()), "Fase", null),
            Opcoes = new(null, false, false, new HashSet<Guid>()), BancasForaDeChamada = [],
            Cadastros = new Dictionary<Guid, CadastroNaRevisao>(),
        };
    }
}
