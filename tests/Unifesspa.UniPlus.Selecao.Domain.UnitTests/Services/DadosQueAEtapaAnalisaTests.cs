namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.Enums;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Exigencias;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Testes.Compartilhado.ExigenciaDaEtapaDeTeste;

/// <summary>
/// Os dados que a etapa analisa: os do público dela e os das exigências dela que se aplicam, estes conforme a classe do documento
/// da mesma exigência, da pessoa candidata e de cada membro da família.
/// </summary>
public sealed class DadosQueAEtapaAnalisaTests
{
    private const string Familia = "COMPOSICAO_FAMILIAR";
    private const string Dependentes = "DEPENDENTES";
    private const string CorOuRaca = "COR_RACA";
    private const string Deficiencia = "TIPO_DEFICIENCIA";
    private const string Escola = "TIPO_ESCOLA";
    private const string Renda = "RENDA_PER_CAPITA";
    private const string Parentesco = "PARENTESCO_MEMBRO_FAMILIA";
    private const string CpfDoDependente = "CPF_DEPENDENTE";
    private const string Mae = "MAE";
    private const string Pai = "PAI";

    private static readonly string Cpf = PersonasDeTeste.FernandaDrumond.Valor;
    private static readonly string OutroCpf = PersonasDeTeste.KevinCarvalho.Valor;

    private static readonly DadoColetado[] Campos =
    [
        Campo(CorOuRaca, "SENSIVEL"), Campo(Deficiencia, "SENSIVEL"), Campo(Escola, "PESSOAL"), Campo(Parentesco, "PESSOAL"),
        Campo(CpfDoDependente, "IDENTIFICADOR"),
    ];

    private static readonly Dictionary<string, ClassificacaoDeProtecao> Derivados = new(StringComparer.Ordinal)
    {
        [Renda] = ClassificacaoDeProtecao.Sensivel,
        [IdadeDoMembro.Idade] = ClassificacaoDeProtecao.Pessoal,
    };

    [Fact(DisplayName = "A condição do público abre os dados dela, sem comparar a classe com a de documento nenhum")]
    public void Publico_AbreOsDadosDaCondicao()
    {
        PredicadoDnf publico = ExibicaoDeTeste.QuandoTodas((CorOuRaca, Operador.Igual, "PARDA"), (Escola, Operador.Igual, "PUBLICA"));

        DaPessoa(publico, etapa => [Exigir(etapa, ClassificacaoDeProtecao.Publico)], (CorOuRaca, "PARDA"), (Escola, "PUBLICA"), (Deficiencia, "FISICA"))
            .Should().BeEquivalentTo([CorOuRaca, Escola]);
    }

    [Theory(DisplayName = "Quem não é do público da etapa, ou não se sabe se é, não tem dado analisado, nem pelas exigências")]
    [InlineData("BRANCA")]
    [InlineData(null)]
    public void Publico_NaoCumprido_NaoAbreNada(string? corOuRaca)
    {
        (string, object)[] dados = corOuRaca is null ? [(Escola, "PUBLICA")] : [(Escola, "PUBLICA"), (CorOuRaca, corOuRaca)];

        DaPessoa(ExibicaoDeTeste.Quando(CorOuRaca, Operador.Igual, "PARDA"),
            etapa => [Exigir(etapa, ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA"))], dados).Should().BeEmpty();
    }

    [Theory(DisplayName = "A exigência abre o dado só quando o documento dela tem classe igual ou maior que a do dado")]
    [InlineData(ClassificacaoDeProtecao.Publico, false)]
    [InlineData(ClassificacaoDeProtecao.Pessoal, true)]
    [InlineData(ClassificacaoDeProtecao.Sensivel, true)]
    public void Exigencia_ComparaAClasse(ClassificacaoDeProtecao documento, bool abre) =>
        DaPessoa(null, etapa => [Exigir(etapa, documento, (Escola, "PUBLICA"))], (Escola, "PUBLICA")).Contains(Escola).Should().Be(abre);

    [Fact(DisplayName = "O documento mais protegido de outra exigência da etapa não libera o dado")]
    public void Exigencia_NaoUsaAClasseDeOutra() =>
        DaPessoa(null,
                etapa => [Exigir(etapa, ClassificacaoDeProtecao.Pessoal, (Deficiencia, "FISICA")), Exigir(etapa, ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA"))],
                (Deficiencia, "FISICA"), (Escola, "PUBLICA"))
            .Should().BeEquivalentTo([Escola]);

    [Fact(DisplayName = "Basta uma das exigências que citam o dado ter documento com a proteção dele")]
    public void Exigencia_BastaUmaQueProtejaODado() =>
        DaPessoa(null,
                etapa => [Exigir(etapa, ClassificacaoDeProtecao.Pessoal, (Deficiencia, "FISICA")), Exigir(etapa, ClassificacaoDeProtecao.Sensivel, (Deficiencia, "FISICA"))],
                (Deficiencia, "FISICA"))
            .Should().BeEquivalentTo([Deficiencia]);

    [Theory(DisplayName = "O documento sem classe reconhecida não abre dado nenhum")]
    [InlineData(0)]
    [InlineData(99)]
    public void DocumentoSemClasse_NaoProtegeDado(int classe) =>
        Enum.GetValues<ClassificacaoDeProtecao>().Should().NotContain(dado => ProtecaoDasExigencias.Protege((ClassificacaoDeProtecao)classe, dado));

    [Fact(DisplayName = "O dado calculado usa a classe congelada na versão")]
    public void Exigencia_DadoCalculado()
    {
        DaPessoa(null, etapa => [Exigir(etapa, ClassificacaoDeProtecao.Identificador, (Renda, "SIM"))], (Renda, "SIM")).Should().BeEmpty();
        DaPessoa(null, etapa => [Exigir(etapa, ClassificacaoDeProtecao.Sensivel, (Renda, "SIM"))], (Renda, "SIM")).Should().BeEquivalentTo([Renda]);
    }

    [Fact(DisplayName = "O dado sem classe não abre, nem pelo documento mais protegido")]
    public void Exigencia_DadoSemClasse_NaoAbre() =>
        DaPessoa(null, etapa => [Exigir(etapa, ClassificacaoDeProtecao.Sensivel, ("DADO_SEM_CLASSE", "SIM"))], ("DADO_SEM_CLASSE", "SIM"))
            .Should().BeEmpty();

    [Fact(DisplayName = "A exigência sem etapa e a de outra etapa não abrem dado")]
    public void Exigencia_ForaDaEtapa_NaoAbre() =>
        DaPessoa(null,
                _ => [Exigir(null, ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA")), Exigir(Guid.CreateVersion7(), ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA"))],
                (Escola, "PUBLICA"))
            .Should().BeEmpty();

    [Fact(DisplayName = "A exigência que não se aplica, ou que não se sabe se aplica, não abre dado")]
    public void Exigencia_NaoAplicavel_NaoAbre()
    {
        Func<Guid, RegraDeComprovacao[]> exigencias = static etapa => [Exigir(etapa, ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA"))];

        DaPessoa(null, exigencias, (Escola, "PRIVADA")).Should().BeEmpty();
        DaPessoa(null, exigencias).Should().BeEmpty();
    }

    [Fact(DisplayName = "Da exigência que se aplica, só abre o dado resolvido")]
    public void Exigencia_DadoNaoResolvido_NaoAbre()
    {
        Dictionary<string, DadoResolvido> dados = Resolvidos((Escola, "PUBLICA"));
        dados[Deficiencia] = DadoResolvido.NaoInformado();
        dados[CorOuRaca] = DadoResolvido.Indeterminado();

        Apurar(null, static etapa => [Exigir(etapa, ClassificacaoDeProtecao.Sensivel, (Escola, "PUBLICA"), (Deficiencia, "FISICA"), (CorOuRaca, "PARDA"))], dados, [])
            .DoCandidato.Should().BeEquivalentTo([Escola]);
    }

    [Fact(DisplayName = "A exigência repetida abre o dado só do membro a quem ela se aplica")]
    public void Membro_AbreSoDeQuemAExigenciaSeAplica()
    {
        DadosAnalisados analisados = Apurar(null, static etapa => [PorMembro(Familia, etapa, ClassificacaoDeProtecao.Pessoal, (Parentesco, Mae))], [],
            [new(Mae, Resolvidos((Parentesco, Mae), (IdadeDoMembro.Nascimento, "1980-01-01"))), new(Pai, Resolvidos((Parentesco, Pai)))]);

        analisados.Inclui(Parentesco, Mae).Should().BeTrue();
        analisados.Inclui(IdadeDoMembro.Nascimento, Mae).Should().BeFalse();
        analisados.Inclui(Parentesco, Pai).Should().BeFalse();
        analisados.Inclui(Parentesco, "OUTRA").Should().BeFalse();
        analisados.Inclui(Parentesco, null).Should().BeFalse();
    }

    [Fact(DisplayName = "A exigência repetida que cita dado da pessoa candidata abre o dado dela, e não do membro")]
    public void Membro_CitaDadoDoCandidato_AbreODoCandidato()
    {
        DadosAnalisados analisados = Apurar(null, static etapa => [PorMembro(Familia, etapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"))],
            Resolvidos((Escola, "PUBLICA")), [new(Mae, Resolvidos((Parentesco, Mae)))]);

        analisados.DoCandidato.Should().BeEquivalentTo([Escola]);
        analisados.PorOcorrencia.Should().BeEmpty();
    }

    [Fact(DisplayName = "Sem membro na família, a exigência repetida não abre nada")]
    public void Membro_SemOcorrencia_NaoAbre() =>
        Apurar(null, static etapa => [PorMembro(Familia, etapa, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"))], Resolvidos((Escola, "PUBLICA")), [])
            .DoCandidato.Should().BeEmpty();

    [Fact(DisplayName = "Ocorrências com o mesmo identificador não se distinguem, e a etapa não analisa nada")]
    public void Membro_OcorrenciaRepetida_NaoAbre() =>
        Apurar(ExibicaoDeTeste.Quando(Escola, Operador.Igual, "PUBLICA"), static _ => [], Resolvidos((Escola, "PUBLICA")),
                [new(Mae, Resolvidos()), new(Mae, Resolvidos())])
            .Should().BeSameAs(DadosAnalisados.Nenhum);

    [Fact(DisplayName = "O mesmo identificador de ocorrência em dois grupos não troca o membro de um pelo do outro")]
    public void Membro_MesmoIdentificadorEmOutroGrupo_UsaODoGrupoDaExigencia()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null);

        DadosAnalisados analisados = Regra(etapa, PorMembro(Dependentes, etapa.Id, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"))).Apurar(
            Formulario(Resolvidos(),
                (Familia, [new(Mae, Resolvidos((Parentesco, Mae)))]),
                (Dependentes, [new(Mae, Resolvidos((Escola, "PUBLICA")))])));

        analisados.Inclui(Escola, Mae).Should().BeTrue();
    }

    [Fact(DisplayName = "O dado de cada pessoa fica no grupo dela, inclusive quando a repetição é da regra que contém a exigência")]
    public void Membro_FicaNoGrupoDaPessoa()
    {
        DadosAnalisados analisados = ApurarOsGrupos(
            static etapa => [PorMembro(Familia, etapa, ClassificacaoDeProtecao.Pessoal, (Parentesco, Mae)),
                TodosPorMembro(Dependentes, Exigir(etapa, ClassificacaoDeProtecao.Identificador, (CpfDoDependente, Cpf)))],
            (Familia, new("1", Resolvidos((Parentesco, Mae)))), (Dependentes, new("2", Resolvidos((CpfDoDependente, Cpf)))));

        analisados.DoCandidato.Should().BeEmpty();
        analisados.PorOcorrencia.Should().HaveCount(2);
        analisados.PorOcorrencia[(Familia, "1")].Should().BeEquivalentTo([Parentesco]);
        analisados.PorOcorrencia[(Dependentes, "2")].Should().BeEquivalentTo([CpfDoDependente]);
    }

    [Fact(DisplayName = "Pessoas de grupos diferentes com o mesmo identificador não se misturam: cada uma abre só o dado do grupo dela")]
    public void Membro_MesmoIdentificadorEmDoisGrupos_NaoSeMistura()
    {
        DadosAnalisados analisados = ApurarOsGrupos(
            static etapa => [PorMembro(Familia, etapa, ClassificacaoDeProtecao.Pessoal, (Parentesco, Mae)),
                PorMembro(Dependentes, etapa, ClassificacaoDeProtecao.Identificador, (CpfDoDependente, Cpf))],
            (Familia, new("1", Resolvidos((Parentesco, Mae)))), (Dependentes, new("1", Resolvidos((CpfDoDependente, Cpf)))));

        analisados.PorOcorrencia.Should().HaveCount(2);
        analisados.PorOcorrencia[(Familia, "1")].Should().BeEquivalentTo([Parentesco]);
        analisados.PorOcorrencia[(Dependentes, "1")].Should().BeEquivalentTo([CpfDoDependente]);
    }

    [Fact(DisplayName = "A exigência que se aplica à pessoa de um grupo não abre o dado da pessoa de outro grupo com o mesmo identificador")]
    public void Membro_ExigenciaDeUmGrupo_NaoAbreODeOutro()
    {
        DadosAnalisados analisados = ApurarOsGrupos(
            static etapa => [PorMembro(Familia, etapa, ClassificacaoDeProtecao.Pessoal, (Parentesco, Mae)),
                PorMembro(Dependentes, etapa, ClassificacaoDeProtecao.Identificador, (CpfDoDependente, Cpf))],
            (Familia, new("1", Resolvidos((Parentesco, Mae)))), (Dependentes, new("1", Resolvidos((CpfDoDependente, OutroCpf)))));

        analisados.Inclui(Parentesco, "1").Should().BeTrue();
        analisados.Inclui(CpfDoDependente, "1").Should().BeFalse();
        analisados.PorOcorrencia.Keys.Should().BeEquivalentTo([(Familia, "1")]);
    }

    [Fact(DisplayName = "Só se citam os dados do público e das exigências da etapa, e a idade é a de cada membro")]
    public void Citacoes_SoDaEtapa()
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, ExibicaoDeTeste.Quando(CorOuRaca, Operador.Igual, "PARDA"));
        DefinicaoFormulario formulario = new([], [], []);

        DependenciasDaInscricao.CitacoesDosGatilhos citacoes = Regra(etapa,
            PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal, (IdadeDoMembro.Idade, 18), (Escola, "PUBLICA")),
            Exigir(null, ClassificacaoDeProtecao.Pessoal, (Deficiencia, "FISICA"))).Citacoes(formulario);

        citacoes.DoCandidato.Should().BeEquivalentTo([CorOuRaca, Escola]);
        citacoes.DeMembro.Should().BeEquivalentTo([(Familia, IdadeDoMembro.Idade)]);
        citacoes.Repetidos.Should().BeEquivalentTo([Familia]);
    }

    private static IReadOnlySet<string> DaPessoa(
        PredicadoDnf? publico, Func<Guid, RegraDeComprovacao[]> exigencias, params (string Dado, object Valor)[] dados) =>
        Apurar(publico, exigencias, Resolvidos(dados), []).DoCandidato;

    private static DadosAnalisados Apurar(
        PredicadoDnf? publico, Func<Guid, RegraDeComprovacao[]> exigencias, Dictionary<string, DadoResolvido> dados, OcorrenciaDoGrupo[] familia)
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, publico);
        return Regra(etapa, exigencias(etapa.Id)).Apurar(Formulario(dados, (Familia, familia)));
    }

    private static AvaliacaoFormulario Formulario(
        Dictionary<string, DadoResolvido> dados, params (string Grupo, OcorrenciaDoGrupo[] Membros)[] grupos) =>
        new(dados, [], [], [.. grupos.Select(static grupo => GrupoVisivel(grupo.Grupo, grupo.Membros))], []);

    private static AvaliacaoGrupo GrupoVisivel(string codigo, OcorrenciaDoGrupo[] membros) =>
        new(codigo, "PAGINA", Ternario.Verdadeiro, Ternario.Falso, EstadoDado.Resolvido, ContagemValida: true, OcorrenciaDoCandidatoValida: true,
            [.. membros.Select(static membro => new AvaliacaoOcorrencia(membro.OcorrenciaId, [], membro.Atributos, EstadoDado.Resolvido))]);

    private static DadosAnalisados ApurarOsGrupos(
        Func<Guid, RegraDeComprovacao[]> exigencias, params (string Grupo, OcorrenciaDoGrupo Pessoa)[] pessoas)
    {
        EtapaProcesso etapa = BancasDaChamadaDeTeste.Etapa(1, null);
        return Regra(etapa, exigencias(etapa.Id)).Apurar(
            Formulario(Resolvidos(), [.. pessoas.Select(static p => (p.Grupo, new[] { p.Pessoa }))]));
    }

    private static RegraDeComprovacao TodosPorMembro(string grupo, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 0, [], itens, grupo).Value!;

    private static DadosQueAEtapaAnalisa Regra(EtapaProcesso etapa, params RegraDeComprovacao[] exigencias) =>
        new(etapa, ConfiguracaoPublicadaDeTeste.ComExigencias(VersoesPublicadasDeTeste.Versao([], Campos), exigencias), Derivados);

    private static Dictionary<string, DadoResolvido> Resolvidos(params (string Dado, object Valor)[] dados) =>
        dados.ToDictionary(static dado => dado.Dado, static dado => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(dado.Valor)), StringComparer.Ordinal);

    private static DadoColetado Campo(string codigo, string classe) =>
        DadoColetadoDeTeste.Coletando(codigo, 1).ComClassificacao(classe).Construir();
}
