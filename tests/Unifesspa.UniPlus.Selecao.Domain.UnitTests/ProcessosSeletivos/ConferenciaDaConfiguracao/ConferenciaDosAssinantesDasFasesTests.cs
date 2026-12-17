namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.ConferenciaDaConfiguracao;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Assinantes;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.ConferenciaDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Conformidade;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using Xunit;

public sealed class ConferenciaDosAssinantesDasFasesTests
{
    private static readonly Guid Unidade = UnidadesDeTeste.Ceps.OrigemId;
    private static readonly Guid OutraUnidade = Guid.NewGuid();
    private static readonly Guid UnidadeComCiclo = Guid.NewGuid();

    [Fact]
    public void Conferir_CausasEntreFases_OrdenaPorFamiliaFaseEPosicao()
    {
        FaseCronograma primeira = Fase(["fora", "ausente", "inativa", "inativa", "sem-aceite"]);
        FaseCronograma segunda = Fase(["fora", "ausente", "ausente"]);
        FaseCronograma terceira = Fase(["inativa", "fora"], UnidadeComCiclo);
        CadastroDosAssinantes cadastro = Cadastro([primeira, segunda, terceira]);

        ConferenciaDosAssinantesDasFases.Conferir([primeira, segunda, terceira], cadastro)
            .Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(
                ("fases[0].assinantes[1]", AssinantesErrorCodes.NaoCadastrado), ("fases[0].assinantes[2]", AssinantesErrorCodes.Inativo),
                ("fases[0].assinantes[3]", AssinantesErrorCodes.Repetido), ("fases[0].assinantes[4]", AssinantesErrorCodes.SemAceiteVigente),
                ("fases[1].assinantes[1]", AssinantesErrorCodes.NaoCadastrado), ("fases[1].assinantes[2]", AssinantesErrorCodes.Repetido),
                ("fases[2].assinantes[0]", AssinantesErrorCodes.Inativo), ("fases[0].assinantes[0]", AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase),
                ("fases[1].assinantes[0]", AssinantesErrorCodes.SemAutoridadePelaUnidadeDaFase), ("fases[2]", AssinantesErrorCodes.HierarquiaComCiclo));
    }

    [Fact]
    public void Conferir_CadastroNaoLido_ApresentaSomenteRepeticoes() =>
        ConferenciaDosAssinantesDasFases.Conferir([Fase(["ausente", "ausente"])], CadastroDosAssinantes.NaoLido)
            .Select(static causa => (causa.Field, causa.Error.Code)).Should().Equal(("fases[0].assinantes[1]", AssinantesErrorCodes.Repetido));

    [Fact]
    public void Conferir_FaseNaoConferidaOuSemLista_NaoApresentaCausas()
    {
        FaseCronograma ignorada = Fase(["ausente"]);
        FaseCronograma vazia = Fase([]);
        ConferenciaDosAssinantesDasFases.Conferir([ignorada, vazia], Cadastro([vazia])).Should().BeEmpty();
    }

    [Fact]
    public void Conferir_FaseSemUnidade_ConservaCausasDaPessoaSemAutoridade()
    {
        FaseCronograma fase = Fase(["fora", "ausente"], semUnidade: true);
        ConferenciaDosAssinantesDasFases.Conferir([fase], Cadastro([fase]))
            .Select(static causa => causa.Error.Code).Should().Equal(AssinantesErrorCodes.NaoCadastrado);
    }

    [Fact]
    public void Painel_CadastroLido_ProjetaCadaCausaDosAssinantesNaDimensaoCronograma()
    {
        ProcessoSeletivo processo = ProcessoParaCongelarPorAssunto.Criar();
        FaseCronograma original = processo.CronogramaFases[0];
        FaseCronograma fase = FaseReidratadaBuilder.De(original).ComAssinantes("fora", "ausente", "ausente", "inativa", "sem-aceite").Montar();
        ConfiguracaoDeclarada configuracao = ConfiguracaoLidaBuilder.Do(processo).TrocandoFase(original.Codigo, fase).Montar();
        CadastrosDaConfiguracao cadastros = CadastrosDeTeste.Para(processo).ComAssinantes(Cadastro([fase]));
        ContextoDaConferencia contexto = ContextoDaConferencia.De(configuracao, cadastros);
        FieldError[] causas = [.. CausasQueImpedemCongelar.Assuntos.Single(static assunto => assunto.Nome == NomeDoAssunto.Assinantes).Causas(contexto)];

        causas.Should().HaveCount(5);
        ChecklistDeConformidade.AvaliarConformidade(configuracao, cadastros)
            .Where(item => causas.Any(causa => item.Codigo == $"{causa.Error.Code}:{causa.Field}"))
            .Select(static item => (item.Codigo, item.Dimensao, item.Mensagem, item.Ok))
            .Should().Equal(causas.Select(static causa => ($"{causa.Error.Code}:{causa.Field}", DimensaoConformidade.Cronograma, causa.Error.Message, false)));
    }

    private static FaseCronograma Fase(string[] codigos, Guid? unidade = null, bool semUnidade = false)
    {
        ModeloDeFase modelo = new("FASE", 1)
        {
            ComUnidade = !semUnidade,
            UnidadeResponsavel = unidade is null ? UnidadesDeTeste.Ceps : new(unidade.Value, "UNIDADE", "UND", "Unidade fictícia")
        };
        return FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!, modelo.Origem(), modelo.Decisoes(), modelo.Publicacoes(), [], codigos).Value!;
    }

    private static CadastroDosAssinantes Cadastro(FaseCronograma[] fases)
    {
        PessoaDoCadastroDeAssinantes[] pessoas = [new("fora", "Pessoa fictícia", OutraUnidade, true, true),
            new("inativa", "Pessoa fictícia", Unidade, false, true), new("sem-aceite", "Pessoa fictícia", Unidade, true, false)];
        return CadastroDosAssinantes.Lido(pessoas.ToDictionary(static pessoa => pessoa.Codigo, StringComparer.Ordinal),
            new([new(Unidade, null), new(OutraUnidade, null), new(UnidadeComCiclo, UnidadeComCiclo)]), fases.Select(static fase => fase.Id).ToHashSet());
    }
}
