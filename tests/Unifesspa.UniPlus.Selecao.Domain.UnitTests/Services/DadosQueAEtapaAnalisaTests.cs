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
/// Os dados que a etapa analisa: os do público dela e os das condições das exigências dela que se aplicam, da pessoa candidata e de
/// cada membro da família.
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
    private const string NomeDoMembro = "NOME_DO_MEMBRO";
    private const string Mae = "MAE";
    private const string Pai = "PAI";

    private static readonly string Cpf = PersonasDeTeste.FernandaDrumond.Valor;
    private static readonly string OutroCpf = PersonasDeTeste.KevinCarvalho.Valor;

    private static readonly DadoColetado[] Campos =
    [
        Campo(CorOuRaca, "SENSIVEL"), Campo(Deficiencia, "SENSIVEL"), Campo(Escola, "PESSOAL"), Campo(Parentesco, "PESSOAL"),
        Campo(ConjuntoBasicoDaInscricao.Nome, "IDENTIFICADOR"), Campo(ConjuntoBasicoDaInscricao.Cpf, "IDENTIFICADOR"),
    ];

    private static readonly GrupoColetado[] Grupos =
    [
        GrupoColetadoDeTeste.Agrupando(Familia, 2).ComCampos(Campo(NomeDoMembro, "IDENTIFICADOR", "NOME_PESSOA")).Construir(),
        GrupoColetadoDeTeste.Agrupando(Dependentes, 3).ComCampos(Campo(CpfDoDependente, "IDENTIFICADOR", "CPF")).Construir(),
    ];

    private static readonly Dictionary<string, ClassificacaoDeProtecao> Derivados = new(StringComparer.Ordinal)
    {
        [Renda] = ClassificacaoDeProtecao.Sensivel,
        [IdadeDoMembro.Idade] = ClassificacaoDeProtecao.Pessoal,
    };

    [Fact(DisplayName = "A condição do público abre os dados dela")]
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

    [Theory(DisplayName = "A exigência que se aplica abre o dado da condição, seja qual for a classe do documento")]
    [InlineData(ClassificacaoDeProtecao.Publico)]
    [InlineData(ClassificacaoDeProtecao.Pessoal)]
    [InlineData(ClassificacaoDeProtecao.Sensivel)]
    public void Exigencia_AbreSejaQualForAClasse(ClassificacaoDeProtecao documento) =>
        DaPessoa(null, etapa => [Exigir(etapa, documento, (Renda, "SIM"), (CorOuRaca, "PARDA"))], (Renda, "SIM"), (CorOuRaca, "PARDA"))
            .Should().BeEquivalentTo([Renda, CorOuRaca]);

    [Fact(DisplayName = "O dado que a versão não classifica também é aberto, e conta como sensível")]
    public void Exigencia_DadoSemClasse_Abre()
    {
        DaPessoa(null, etapa => [Exigir(etapa, ClassificacaoDeProtecao.Publico, ("DADO_SEM_CLASSE", "SIM"))], ("DADO_SEM_CLASSE", "SIM"))
            .Should().BeEquivalentTo(["DADO_SEM_CLASSE"]);

        EtapaProcesso etapa = ComBanca(null);
        Regra(etapa, Exigir(etapa.Id, ClassificacaoDeProtecao.Publico, ("DADO_SEM_CLASSE", "SIM"))).ClassesDosDados()
            .Should().Equal(ClassificacaoDeProtecao.Sensivel, ClassificacaoDeProtecao.Identificador);
    }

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

        analisados.Inclui(Parentesco, Familia, Mae).Should().BeTrue();
        analisados.Inclui(IdadeDoMembro.Nascimento, Familia, Mae).Should().BeFalse();
        analisados.Inclui(Parentesco, Familia, Pai).Should().BeFalse();
        analisados.Inclui(Parentesco, Familia, "OUTRA").Should().BeFalse();
        analisados.DoCandidato.Should().BeEmpty();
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

    [Fact(DisplayName = "Ocorrências com o mesmo identificador não se distinguem, e a apuração falha")]
    public void Membro_OcorrenciaRepetida_Falha() =>
        Regra(ComBanca(ExibicaoDeTeste.Quando(Escola, Operador.Igual, "PUBLICA"))).ApurarComDocumentos(
                Formulario(Resolvidos((Escola, "PUBLICA")), (Familia, [new(Mae, Resolvidos()), new(Mae, Resolvidos())])),
                EntradaDaAvaliacaoDaInscricao.SemApresentacoes, new HashSet<Guid>())
            .IsFailure.Should().BeTrue();

    [Fact(DisplayName = "O mesmo identificador de ocorrência em dois grupos não troca o membro de um pelo do outro")]
    public void Membro_MesmoIdentificadorEmOutroGrupo_UsaODoGrupoDaExigencia()
    {
        EtapaProcesso etapa = ComBanca(null);

        DadosAnalisados analisados = Regra(etapa, PorMembro(Dependentes, etapa.Id, ClassificacaoDeProtecao.Pessoal, (Escola, "PUBLICA"))).SemApresentarDocumento(
            Formulario(Resolvidos(),
                (Familia, [new(Mae, Resolvidos((Parentesco, Mae)))]),
                (Dependentes, [new(Mae, Resolvidos((Escola, "PUBLICA")))])));

        analisados.Inclui(Escola, Dependentes, Mae).Should().BeTrue();
        analisados.PorOcorrencia.Should().ContainSingle();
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

        analisados.Inclui(Parentesco, Familia, "1").Should().BeTrue();
        analisados.Inclui(CpfDoDependente, Dependentes, "1").Should().BeFalse();
        analisados.PorOcorrencia.Keys.Should().BeEquivalentTo([(Familia, "1")]);
    }

    [Fact(DisplayName = "Só se citam os dados do público e das exigências da etapa, e a idade é a de cada membro")]
    public void Citacoes_SoDaEtapa()
    {
        EtapaProcesso etapa = ComBanca(ExibicaoDeTeste.Quando(CorOuRaca, Operador.Igual, "PARDA"));
        DefinicaoFormulario formulario = new([], [], []);

        DependenciasDaInscricao.CitacoesDosGatilhos citacoes = Regra(etapa,
            PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal, (IdadeDoMembro.Idade, 18), (Escola, "PUBLICA")),
            Exigir(null, ClassificacaoDeProtecao.Pessoal, (Deficiencia, "FISICA"))).CitacoesDosDocumentos(formulario);

        citacoes.DoCandidato.Should().BeEquivalentTo([CorOuRaca, Escola]);
        citacoes.DeMembro.Should().BeEquivalentTo([(Familia, IdadeDoMembro.Idade)]);
        citacoes.Repetidos.Should().BeEquivalentTo([Familia]);
    }

    [Theory(DisplayName = "Só a análise documental e a pré-análise analisam o CPF e o dado de familiar, e toda banca, o nome citado")]
    [InlineData(TipoDeBanca.AnaliseDocumental, true)]
    [InlineData(TipoDeBanca.PreAnaliseDocumental, true)]
    [InlineData(TipoDeBanca.Heteroidentificacao, false)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial, false)]
    public void CpfEFamilia_SoNaAnaliseENaPreAnalise(TipoDeBanca tipo, bool analisa)
    {
        EtapaProcesso etapa = ComBanca(ExibicaoDeTeste.Quando(ConjuntoBasicoDaInscricao.Cpf, Operador.Igual, Cpf), tipo);

        DadosAnalisados analisados = Regra(etapa, Exigir(etapa.Id, ClassificacaoDeProtecao.Pessoal, (ConjuntoBasicoDaInscricao.Nome, "Pessoa de teste")),
            PorMembro(Dependentes, etapa.Id, ClassificacaoDeProtecao.Pessoal, (CpfDoDependente, OutroCpf))).SemApresentarDocumento(Formulario(
                Resolvidos((ConjuntoBasicoDaInscricao.Cpf, Cpf), (ConjuntoBasicoDaInscricao.Nome, "Pessoa de teste")),
                (Dependentes, [new("1", Resolvidos((CpfDoDependente, OutroCpf)))])));

        analisados.DoCandidato.Should().BeEquivalentTo(
            analisa ? [ConjuntoBasicoDaInscricao.Cpf, ConjuntoBasicoDaInscricao.Nome] : new[] { ConjuntoBasicoDaInscricao.Nome });
        analisados.PorOcorrencia.Should().HaveCount(analisa ? 1 : 0);
    }

    [Theory(DisplayName = "A análise documental e a pré-análise identificam as pessoas dos grupos de que pedem documento, pelo formato do campo")]
    [InlineData(TipoDeBanca.AnaliseDocumental)]
    [InlineData(TipoDeBanca.PreAnaliseDocumental)]
    public void Identificacao_NaAnaliseENaPreAnalise(TipoDeBanca tipo)
    {
        EtapaProcesso etapa = ComBanca(null, tipo);

        DadosQueAEtapaAnalisa daFamilia = Regra(etapa, PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal));
        DadosQueAEtapaAnalisa dosDependentes = Regra(etapa, PorMembro(Dependentes, etapa.Id, ClassificacaoDeProtecao.Pessoal));

        daFamilia.DadosDeIdentificacao.Should().Equal(ConjuntoBasicoDaInscricao.Nome, ConjuntoBasicoDaInscricao.Cpf);
        daFamilia.CamposDosFamiliares.Should().ContainSingle().Which.Should().Be(KeyValuePair.Create(Familia, ((string?)NomeDoMembro, (string?)null)));
        dosDependentes.CamposDosFamiliares.Should().ContainSingle().Which.Should().Be(
            KeyValuePair.Create(Dependentes, ((string?)null, (string?)CpfDoDependente)));
        daFamilia.ClassesDosDados().Should().Equal(ClassificacaoDeProtecao.Identificador);
    }

    [Theory(DisplayName = "As demais bancas identificam só a pessoa candidata, pelo nome")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public void Identificacao_NasOutrasBancas(TipoDeBanca tipo)
    {
        EtapaProcesso etapa = ComBanca(null, tipo);

        DadosQueAEtapaAnalisa regra = Regra(etapa, PorMembro(Familia, etapa.Id, ClassificacaoDeProtecao.Pessoal));

        regra.DadosDeIdentificacao.Should().Equal(ConjuntoBasicoDaInscricao.Nome);
        regra.CamposDosFamiliares.Should().BeEmpty();
    }

    [Fact(DisplayName = "O dado que o documento comprova é de familiar quando se lê no grupo em que ele se repete, e não entra nas citações")]
    public void Comprovados_DaPessoaCandidataEDeFamiliar()
    {
        EtapaProcesso etapa = ComBanca(null);
        RegraDeComprovacao daFamilia = Comprovando(Familia, etapa, NomeDoMembro, Escola, IdadeDoMembro.Idade, CpfDoDependente);
        RegraDeComprovacao semPessoa = Comprovando(null, etapa, Renda, NomeDoMembro);
        RegraDeComprovacao semDados = Comprovando(null, etapa);

        DadosQueAEtapaAnalisa regra = Regra(etapa, daFamilia, semPessoa, semDados, Comprovando(null, ComBanca(null), Escola));

        regra.DadosComprovados.Keys.Should().BeEquivalentTo([daFamilia.DocumentoExigido!.Id, semPessoa.DocumentoExigido!.Id]);
        regra.DadosComprovados[daFamilia.DocumentoExigido.Id].Should().BeEquivalentTo(new (string, IReadOnlyList<string>?)[]
            { (NomeDoMembro, [Familia]), (Escola, null), (IdadeDoMembro.Idade, [Familia]), (CpfDoDependente, []) });
        regra.DadosComprovados[semPessoa.DocumentoExigido.Id].Should().BeEquivalentTo(new (string, IReadOnlyList<string>?)[] { (Renda, null), (NomeDoMembro, []) });
        regra.CitacoesDosDocumentos(new([], [], [])).DoCandidato.Should().BeEmpty();
        regra.ClassesDosDados().Should().BeEquivalentTo(
            [ClassificacaoDeProtecao.Identificador, ClassificacaoDeProtecao.Pessoal, ClassificacaoDeProtecao.Sensivel]);
    }

    [Theory(DisplayName = "Na heteroidentificação e na biopsicossocial, o documento não comprova CPF nem dado de familiar")]
    [InlineData(TipoDeBanca.Heteroidentificacao)]
    [InlineData(TipoDeBanca.AvaliacaoBiopsicossocial)]
    public void Comprovados_NasOutrasBancas(TipoDeBanca tipo)
    {
        EtapaProcesso etapa = ComBanca(null, tipo);

        DadosQueAEtapaAnalisa regra = Regra(etapa, Comprovando(Familia, etapa, NomeDoMembro, Escola, ConjuntoBasicoDaInscricao.Cpf, CpfDoDependente));

        regra.DadosComprovados.Values.Single().Should().Equal((Escola, null));
    }

    private static RegraDeComprovacao Comprovando(string? grupo, EtapaProcesso etapa, params string[] dados) => RegraDeComprovacao.CriarRegraDeDocumento(
        DocumentoExigidoDeTeste.Novo().NaEtapa(etapa.Id).ComProtecao(ProtecaoDoDocumentoDeTeste.De(ClassificacaoDeProtecao.Sensivel))
            .ComDadosComprovados(dados).Criar().Value!, 0, grupoDoFormularioParaRepeticao: grupo).Value!;

    private static IReadOnlySet<string> DaPessoa(
        PredicadoDnf? publico, Func<Guid, RegraDeComprovacao[]> exigencias, params (string Dado, object Valor)[] dados) =>
        Apurar(publico, exigencias, Resolvidos(dados), []).DoCandidato;

    private static DadosAnalisados Apurar(
        PredicadoDnf? publico, Func<Guid, RegraDeComprovacao[]> exigencias, Dictionary<string, DadoResolvido> dados, OcorrenciaDoGrupo[] familia)
    {
        EtapaProcesso etapa = ComBanca(publico);
        return Regra(etapa, exigencias(etapa.Id)).SemApresentarDocumento(Formulario(dados, (Familia, familia)));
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
        EtapaProcesso etapa = ComBanca(null);
        return Regra(etapa, exigencias(etapa.Id)).SemApresentarDocumento(
            Formulario(Resolvidos(), [.. pessoas.Select(static p => (p.Grupo, new[] { p.Pessoa }))]));
    }

    private static RegraDeComprovacao TodosPorMembro(string grupo, params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 0, [], itens, grupo).Value!;

    private static DadosQueAEtapaAnalisa Regra(EtapaProcesso etapa, params RegraDeComprovacao[] exigencias)
    {
        ConfiguracaoPublicada configuracao = BancasDaChamadaDeTeste.Configuracao(BancasDaChamadaDeTeste.Fase(), [etapa],
            new Dictionary<string, string[]?>(), ConfiguracaoPublicadaDeTeste.ComExigencias(VersoesPublicadasDeTeste.Versao([], Campos, Grupos), exigencias));
        return new(etapa.CondicaoDoPublico, ExigenciasDaBanca.De(configuracao, etapa.Bancas.Single()), configuracao, Derivados,
            FasePosteriorDeTeste.Nenhuma(configuracao));
    }

    private static EtapaProcesso ComBanca(PredicadoDnf? publico, TipoDeBanca tipo = TipoDeBanca.AnaliseDocumental) =>
        BancasDaChamadaDeTeste.Etapa(1, publico, BancasDaChamadaDeTeste.Banca(
            "banca", tipo, tipo == TipoDeBanca.PreAnaliseDocumental ? PapelDaBanca.ConfereEPedeReenvio : PapelDaBanca.AvaliaOMerito));

    private static Dictionary<string, DadoResolvido> Resolvidos(params (string Dado, object Valor)[] dados) =>
        dados.ToDictionary(static dado => dado.Dado, static dado => DadoResolvido.Resolvido(JsonSerializer.SerializeToElement(dado.Valor)), StringComparer.Ordinal);

    private static DadoColetado Campo(string codigo, string classe, string? formato = null) =>
        (formato is null ? DadoColetadoDeTeste.Coletando(codigo, 1) : DadoColetadoDeTeste.Coletando(codigo, 1).DeTexto(formato))
            .ComClassificacao(classe).Construir();
}
