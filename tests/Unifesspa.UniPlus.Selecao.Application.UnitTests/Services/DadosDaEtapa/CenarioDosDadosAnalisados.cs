namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.DadosDaEtapa;

using System.Text.Json;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.ComposicaoDasBancas;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using DocumentoDaVersao = Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao.DocumentoCongelado;

/// <summary>
/// Um processo com as versões que o teste publicar, cada uma com as etapas e as exigências dela, em que a inscrição pergunta o CPF,
/// os nomes, a cor ou raça, a deficiência, o CID, a escola, o nome da mãe, o RG, o número da CIN, a data de nascimento, os membros da família
/// e os dependentes, e uma inscrição enviada com as respostas que o teste der.
/// </summary>
internal sealed class CenarioDosDadosAnalisados
{
    internal const string Cpf = "CPF";
    internal const string CorOuRaca = "COR_RACA";
    internal const string Deficiencia = "TIPO_DEFICIENCIA";
    internal const string Cid = "CID";
    internal const string Escola = "TIPO_ESCOLA";
    internal const string Familia = "COMPOSICAO_FAMILIAR";
    internal const string NomeDoMembro = "NOME_MEMBRO_FAMILIA";
    internal const string CpfDoMembro = "CPF_MEMBRO_FAMILIA";
    internal const string ContaNoFgtsDoMembro = "TEM_CONTA_FGTS_MEMBRO_FAMILIA";
    internal const string NomeDeQuemEDaFamilia = "Pessoa de teste";
    internal const string Dependentes = "DEPENDENTES";
    internal const string CpfDoDependente = "CPF_DEPENDENTE";
    internal const string RendaDeclarada = "RENDA_DECLARADA";
    internal const string NomeDaMae = "NOME_MAE";
    internal const string NumeroDoRg = "RG_NUMERO";
    internal const string Nascimento = "DATA_NASCIMENTO";
    internal const string FaixaEtaria = "FAIXA_ETARIA";
    internal const string IdadeNoEnvio = "IDADE_NA_DATA_DO_ENVIO";
    internal const string IdadeNaHabilitacao = "IDADE_NO_ENVIO_DA_HABILITACAO";
    internal const string ParentescosDaFamilia = "PARENTESCOS_DA_FAMILIA";
    internal const string MunicipioDeResidencia = "MUNICIPIO_RESIDENCIA";

    private const string Esquema = "0.0.1";
    private static readonly DateTimeOffset Instante = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly Dictionary<string, string[]> Opcoes = new(StringComparer.Ordinal)
    {
        [CorOuRaca] = ["BRANCA", "PARDA"],
        [Deficiencia] = ["FISICA", "VISUAL"],
        [Escola] = ["PRIVADA", "PUBLICA"],
        [CandidatoComoMembro.DadoParentesco] = ["MAE", "IRMAO", CandidatoComoMembro.ProprioCandidato],
    };

    private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
    private readonly List<VersaoConfiguracao> _versoes = [];
    private readonly Dictionary<string, JsonElement> _respostas = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (JsonElement Valor, DateOnly Referencia)> _idadesGravadas = new(StringComparer.Ordinal);
    private readonly List<(string Grupo, OcorrenciaDeGrupoInscricao Pessoa)> _pessoas = [];
    private JsonElement? _municipioGravado;

    internal CenarioDosDadosAnalisados(Guid? processoId = null, Guid? inscricaoId = null)
    {
        ProcessoId = processoId ?? Guid.CreateVersion7();
        InscricaoId = inscricaoId ?? Guid.CreateVersion7();
        _codecs.LeAVersao(Esquema).Returns(true);
        Processos.ObterVersoesAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => _versoes.ToList());
        Processos.ObterVersaoDoProcessoAsync(ProcessoId, Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(chamada => _versoes.SingleOrDefault(versao => versao.Id == chamada.ArgAt<Guid>(1)));
        Processos.ListarBancasNoCadastroDaUnidadeAsync(ProcessoId, Arg.Any<CancellationToken>()).Returns(_ => BancasDaUnidade.ToList());
        Respostas.LerAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<RespostasPedidas>(), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<RespostasLidas>)[Lida(chamada.Arg<RespostasPedidas>())]);
        Inscricoes.ObterResumosAsync(ProcessoId, Arg.Any<IReadOnlyList<Guid>>(), new(false, false), Arg.Any<CancellationToken>())
            .Returns(chamada => (IReadOnlyList<ResumoDaInscricaoDoProcesso>)[.. chamada.Arg<IReadOnlyList<Guid>>().Where(id => id == InscricaoId).Select(Resumo)]);
    }

    internal Guid ProcessoId { get; }

    internal Guid InscricaoId { get; }

    internal SituacaoInscricao Situacao { get; set; } = SituacaoInscricao.Enviada;

    /// <summary>Por chave da banca, os itens que ela confere na próxima versão publicada.</summary>
    internal Dictionary<string, ItemDeConferencia[]> ItensDeConferencia { get; } = [];

    /// <summary>Por chave da banca, as modalidades que ela atende na próxima versão publicada; a ausente não declara nenhuma.</summary>
    internal Dictionary<string, string[]?> ModalidadesDasBancas { get; } = [];

    /// <summary>As ofertas de curso da próxima versão publicada; sem nenhuma, a versão não declara o quadro de vagas.</summary>
    internal List<ConfiguracaoDistribuicaoVagas> Ofertas { get; } = [];

    /// <summary>Os rótulos que a próxima versão publicada declara para as opções dos dados; sem nenhum, valem os do catálogo.</summary>
    internal List<OpcaoDoDado> RotulosDeclarados { get; } = [];

    /// <summary>Se a versão tem também o formulário da habilitação, que pergunta a renda.</summary>
    internal bool ComHabilitacao { get; init; }

    /// <summary>Se a próxima versão publicada exige a resposta de cor ou raça.</summary>
    internal bool CorOuRacaObrigatoria { get; set; }

    /// <summary>As bancas que a unidade mantém no processo, na ordem do cadastro.</summary>
    internal List<BancaNoCadastroDaUnidade> BancasDaUnidade { get; } = [];

    /// <summary>Se a própria pessoa candidata é um dos membros da família na próxima versão publicada.</summary>
    internal bool FamiliaIncluiCandidato { get; set; }

    /// <summary>Se o CPF de cada familiar é obrigatório na próxima versão publicada.</summary>
    internal bool CpfDoMembroObrigatorio { get; set; }

    internal IProcessoSeletivoRepository Processos { get; } = Substitute.For<IProcessoSeletivoRepository>();

    internal IInscricaoRepository Inscricoes { get; } = Substitute.For<IInscricaoRepository>();

    internal ILeitorDasRespostasDasInscricoes Respostas { get; } = Substitute.For<ILeitorDasRespostasDasInscricoes>();

    internal ConfiguracaoVigenteDoProcesso Configuracoes => new(Processos, _codecs);

    internal IRegistroCodecsEnvelope Codecs => _codecs;

    /// <summary>A última versão publicada; nula antes da primeira.</summary>
    internal VersaoConfiguracao? Vigente => _versoes.LastOrDefault();

    /// <summary>Publica uma versão, que sucede a anterior; a inscrição fica fixada na primeira.</summary>
    internal Guid Publicar(IReadOnlyList<EtapaProcesso> etapas, params RegraDeComprovacao[] exigencias)
    {
        DocumentoDaVersao documento = new([(byte)(_versoes.Count + 1)], Esquema, "canonical-json/sha256@v1", new string('a', 64));
        VersaoConfiguracao versao = _versoes.Count == 0
            ? VersaoConfiguracao.Abrir(ProcessoId, documento, Guid.CreateVersion7(), "conta-de-teste", Instante)
            : VersaoConfiguracao.Suceder(_versoes[^1], documento, Guid.CreateVersion7(), "conta-de-teste", Instante.AddDays(_versoes.Count));
        _codecs.Reidratar(versao).Returns(Result<EnvelopeReidratado>.Success(new(Configuracao(etapas, exigencias),
            DadosEdital.Criar("001/2027", Instante, Instante.AddDays(30), Guid.CreateVersion7()).Value!, new string('a', 64), "America/Belem", null, null,
            new DadosDeCatalogoDaConfiguracaoPublicada(ValoresSelecionaveisCongelados: Valores(), DadosDerivadosCongelados: Calculados(),
                AgregadosDosGrupos: [new(ParentescosDaFamilia, Familia, CandidatoComoMembro.DadoParentesco, OperacaoAgregado.ValoresPresentes)]))));
        _versoes.Add(versao);
        return versao.Id;
    }

    internal CenarioDosDadosAnalisados Responder(string dado, string valor)
    {
        _respostas[dado] = Texto(valor);
        return this;
    }

    /// <summary>A idade da pessoa candidata que o envio gravou, com a data em que foi calculada.</summary>
    internal CenarioDosDadosAnalisados ComIdadeGravada(string dado, int anos, DateOnly referencia)
    {
        _idadesGravadas[dado] = (JsonSerializer.SerializeToElement(anos), referencia);
        return this;
    }

    /// <summary>O município de residência que o envio gravou.</summary>
    internal CenarioDosDadosAnalisados ComMunicipioGravado(JsonElement municipio)
    {
        _municipioGravado = municipio;
        return this;
    }

    internal CenarioDosDadosAnalisados ComMembro(string id, string parentesco, string nascimento) => ComPessoa(Familia, id,
        (CandidatoComoMembro.DadoParentesco, parentesco), (IdadeDoMembro.Nascimento, nascimento), (NomeDoMembro, NomeDeQuemEDaFamilia));

    /// <summary>O familiar com o nome e o CPF dele.</summary>
    internal CenarioDosDadosAnalisados ComFamiliar(string id, string parentesco, string nome, string cpf) => ComPessoa(Familia, id,
        (CandidatoComoMembro.DadoParentesco, parentesco), (NomeDoMembro, nome), (CpfDoMembro, cpf));

    /// <summary>A própria pessoa candidata como membro da família, sem o nome nem o CPF, que o formulário não pergunta de novo.</summary>
    internal CenarioDosDadosAnalisados ComMembroCandidato(string id) =>
        ComPessoa(Familia, id, (CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato));

    /// <summary>A resposta à pergunta sobre usar o nome social, com os dois nomes.</summary>
    internal CenarioDosDadosAnalisados ComNomes(string civil, string social, bool desejaNomeSocial)
    {
        _respostas[ConjuntoBasicoDaInscricao.DesejaNomeSocial] = JsonSerializer.SerializeToElement(desejaNomeSocial);
        return Responder(ConjuntoBasicoDaInscricao.Nome, civil).Responder(ConjuntoBasicoDaInscricao.NomeSocial, social);
    }

    /// <summary>O familiar com a idade ou a maioridade que o envio gravou, na data em que foi calculada.</summary>
    internal CenarioDosDadosAnalisados ComMembroComIdadeGravada(string id, string nascimento, string dado, object valor, DateOnly referencia)
    {
        ComMembro(id, "IRMAO", nascimento);
        (string grupo, OcorrenciaDeGrupoInscricao pessoa) = _pessoas[^1];
        _pessoas[^1] = (grupo, pessoa with
        {
            Calculadas = new Dictionary<string, RespostaCalculadaComData>(StringComparer.Ordinal)
            {
                [dado] = new(JsonSerializer.SerializeToElement(valor), referencia),
            },
        });
        return this;
    }

    /// <summary>A resposta do último familiar informado sobre ter conta no FGTS.</summary>
    internal CenarioDosDadosAnalisados ComContaNoFgts(bool tem)
    {
        (string grupo, OcorrenciaDeGrupoInscricao pessoa) = _pessoas[^1];
        Dictionary<string, JsonElement> respostas = new(pessoa.Respostas, StringComparer.Ordinal)
        {
            [ContaNoFgtsDoMembro] = JsonSerializer.SerializeToElement(tem),
        };
        _pessoas[^1] = (grupo, pessoa with { Respostas = respostas });
        return this;
    }

    internal CenarioDosDadosAnalisados ComDependente(string id, string cpf) => ComPessoa(Dependentes, id, (CpfDoDependente, cpf));

    private CenarioDosDadosAnalisados ComPessoa(string grupo, string id, params (string Dado, string Valor)[] respostas)
    {
        _pessoas.Add((grupo, new(id, respostas.ToDictionary(static r => r.Dado, static r => Texto(r.Valor), StringComparer.Ordinal))));
        return this;
    }

    /// <summary>O fuso institucional que a apuração resolve; o teste o faz falhar para simular a apuração que não termina.</summary>
    internal IResolvedorFusoInstitucional Fuso { get; } = FusoEmUtc();

    internal DatasDeReferenciaDasVersoesDivulgadas Datas => new(Processos, _codecs);

    internal ResolucaoDosDadosDasInscricoes Resolucao() => new(new(Processos, _codecs), Respostas, Datas, Fuso);

    private static IResolvedorFusoInstitucional FusoEmUtc()
    {
        IResolvedorFusoInstitucional fuso = Substitute.For<IResolvedorFusoInstitucional>();
        fuso.Resolver().Returns(Result<TimeZoneInfo>.Success(TimeZoneInfo.Utc));
        return fuso;
    }

    private ConfiguracaoPublicada Configuracao(IReadOnlyList<EtapaProcesso> etapas, RegraDeComprovacao[] exigencias)
    {
        FaseCronograma inscricao = FormularioDeTeste.FaseDeInscricao(1);
        FaseCronograma chamada = BancasDaChamadaDeTeste.Fase();
        FormularioProcesso formulario = Formulario(PapelDoFormularioDeTeste.Inscricao, inscricao);
        FormularioProcesso[] daHabilitacao = ComHabilitacao ? [Formulario(PapelDoFormularioDeTeste.Habilitacao, chamada)] : [];
        ConfiguracaoPublicada comPerguntas = VersoesPublicadasDeTeste.Versao([formulario, .. daHabilitacao],
            [.. Perguntas(formulario), .. daHabilitacao.Select(static habilitacao => Pergunta(RendaDeclarada, 1, "PESSOAL", habilitacao).DeTexto("LIVRE").Construir())],
            [GrupoDaFamilia(formulario, FamiliaIncluiCandidato, CpfDoMembroObrigatorio), GrupoDosDependentes(formulario)], [inscricao]);
        ConfiguracaoPublicada comEtapas = BancasDaChamadaDeTeste.Configuracao(chamada, etapas,
            ItensDeConferencia.Keys.Union(ModalidadesDasBancas.Keys).ToDictionary(static chave => chave, chave => ModalidadesDasBancas.GetValueOrDefault(chave)),
            ConfiguracaoPublicadaDeTeste.ComExigencias(comPerguntas, exigencias), ItensDeConferencia);
        return new(comEtapas.Cronograma, comEtapas.Avaliacao, ComAsOfertas(comEtapas.Vagas), comEtapas.Exigencias, ComOsRotulos(comEtapas.Coleta), comEtapas.DivulgacaoETaxa, null)
        {
            DatasDeReferenciaDosDados = DatasDasIdades(),
        };
    }

    private VagasDeclaradas ComAsOfertas(VagasDeclaradas vagas) => Ofertas.Count == 0 ? vagas : new(
        [.. Ofertas], vagas.OpcoesDeCurso, vagas.AplicaFada, vagas.Fada, vagas.Cascata, vagas.AtendimentoEspecializado, vagas.Preenchimento);

    private ColetaDeclarada ComOsRotulos(ColetaDeclarada coleta) => RotulosDeclarados.Count == 0 ? coleta : new(coleta.Campos, coleta.GruposColetados,
        coleta.Formularios, coleta.TermosExigidos, [.. RotulosDeclarados], coleta.RegrasDerivacao, coleta.ReferenciaTemporalDados);

    private static DatasDeReferenciaDosDados.DataDoDado[] DatasDasIdades() =>
        [.. new[] { IdadeDoMembro.Idade, IdadeDoMembro.Maioridade, FaixaEtaria }.Select(static dado => new DatasDeReferenciaDosDados.DataDoDado(dado, new DateOnly(2027, 1, 1), null))];

    private static FormularioProcesso Formulario(PapelDoFormularioDeTeste papel, FaseCronograma fase) => FormularioProcesso.Criar(
        FormularioDeTeste.DeclaradoNoPapel(papel, fase.Id), CronogramaDoProcesso.Do([fase]), null, FormularioDeTeste.Paginas(papel)).Value!;

    private DadoColetado[] Perguntas(FormularioProcesso formulario) =>
    [
        Pergunta(Cpf, 1, "IDENTIFICADOR", formulario).DeTexto("CPF").Construir(),
        Pergunta(CorOuRaca, 2, "SENSIVEL", formulario).DoTipo(TipoDeCampo.EscolhaUnica)
            .ComObrigatoriedade(CorOuRacaObrigatoria ? Obrigatoriedade.Sempre : Obrigatoriedade.Nunca).Construir(),
        Pergunta(Deficiencia, 3, "SENSIVEL", formulario).DoTipo(TipoDeCampo.EscolhaUnica).Construir(),
        Pergunta(Cid, 4, "SENSIVEL", formulario).DeTexto("LIVRE").Construir(),
        Pergunta(Escola, 5, "PESSOAL", formulario).DoTipo(TipoDeCampo.EscolhaUnica).Construir(),
        Pergunta(NomeDaMae, 8, "PESSOAL", formulario).DeTexto("NOME_PESSOA").Construir(),
        Pergunta(NumeroDoRg, 9, "IDENTIFICADOR", formulario).DeTexto("LIVRE").Construir(),
        Pergunta(Nascimento, 10, "PESSOAL", formulario).DoTipo(TipoDeCampo.Data).Construir(),
        Pergunta(ConjuntoBasicoDaInscricao.Nome, 11, "IDENTIFICADOR", formulario).DeTexto("NOME_PESSOA").Construir(),
        Pergunta(ConjuntoBasicoDaInscricao.DesejaNomeSocial, 12, "PESSOAL", formulario).Construir(),
        Pergunta(ConjuntoBasicoDaInscricao.NomeSocial, 13, "IDENTIFICADOR", formulario).DeTexto("NOME_PESSOA").Construir(),
        Pergunta(ConjuntoBasicoDaInscricao.CinNumero, 14, "IDENTIFICADOR", formulario).DeTexto("CPF").Construir(),
    ];

    private static DadoColetadoDeTeste Pergunta(string codigo, int ordem, string classe, FormularioProcesso formulario) =>
        DadoColetadoDeTeste.Coletando(codigo, ordem).ComClassificacao(classe).NaSecao(FormularioDeTeste.Secao).NoFormulario(formulario);

    private static GrupoColetado GrupoDaFamilia(FormularioProcesso formulario, bool incluiCandidato, bool cpfObrigatorio) =>
        GrupoColetadoDeTeste.Agrupando(Familia, 6).NoFormulario(formulario).IncluindoOCandidato(incluiCandidato)
            .ComOcorrencias(incluiCandidato ? 1 : 0, 5).ComCampos(
            DadoColetadoDeTeste.Coletando(CandidatoComoMembro.DadoParentesco, 0).ComClassificacao("PESSOAL").DoTipo(TipoDeCampo.EscolhaUnica)
                .ComObrigatoriedade(incluiCandidato ? Obrigatoriedade.Sempre : Obrigatoriedade.Nunca).Construir(),
            DadoColetadoDeTeste.Coletando(NomeDoMembro, 1).ComClassificacao("IDENTIFICADOR").DeTexto("NOME_PESSOA").Construir(),
            DadoColetadoDeTeste.Coletando(IdadeDoMembro.Nascimento, 2).ComClassificacao("PESSOAL").DoTipo(TipoDeCampo.Data).Construir(),
            DadoColetadoDeTeste.Coletando(CpfDoMembro, 3).ComClassificacao("IDENTIFICADOR").DeTexto("CPF")
                .ComObrigatoriedade(cpfObrigatorio ? Obrigatoriedade.Sempre : Obrigatoriedade.Nunca).Construir(),
            DadoColetadoDeTeste.Coletando(ContaNoFgtsDoMembro, 4).ComClassificacao("PESSOAL").Construir()).Construir();

    private static GrupoColetado GrupoDosDependentes(FormularioProcesso formulario) =>
        GrupoColetadoDeTeste.Agrupando(Dependentes, 7).NoFormulario(formulario).ComCampos(
            DadoColetadoDeTeste.Coletando(CpfDoDependente, 0).ComClassificacao("IDENTIFICADOR").DeTexto("CPF").Construir()).Construir();

    private static Dictionary<string, IReadOnlyList<ValorDominioDeclaradoCongelado>?> Valores() => Opcoes.ToDictionary(
        static dado => dado.Key,
        static dado => (IReadOnlyList<ValorDominioDeclaradoCongelado>?)[.. dado.Value.Select(static (codigo, ordem) => new ValorDominioDeclaradoCongelado(codigo, codigo, ordem))],
        StringComparer.Ordinal);

    private static Dictionary<string, DadoDerivadoCongelado> Calculados() => new[]
    {
        Calculado(FaixaEtaria, "Faixa etária", TipoDoDado.Numerico),
        Calculado(IdadeNoEnvio, "Idade na data do envio", TipoDoDado.Numerico),
        Calculado(IdadeNaHabilitacao, "Idade no envio da habilitação", TipoDoDado.Numerico),
        Calculado(IdadeDoMembro.Idade, "Idade", TipoDoDado.Numerico),
        Calculado(IdadeDoMembro.Maioridade, "Maior de idade", TipoDoDado.SimOuNao),
        Calculado(ParentescosDaFamilia, "Parentescos na família", TipoDoDado.Opcao, QuantidadeDeValores.VariosValores),
        Calculado(MunicipioDeResidencia, "Município de residência", TipoDoDado.Opcao),
    }.ToDictionary(static dado => dado.Codigo, StringComparer.Ordinal);

    private static DadoDerivadoCongelado Calculado(
        string codigo, string nome, TipoDoDado tipo, QuantidadeDeValores quantidade = QuantidadeDeValores.ValorUnico) =>
        new(codigo, nome, nome, null, tipo, quantidade, "PESSOAL", "CUMPRIMENTO_OBRIGACAO_LEGAL", "Finalidade");

    private ResumoDaInscricaoDoProcesso Resumo(Guid id) => new(id, null, Situacao, _versoes[0].Id, null, null, null, null, Instante);

    /// <summary>Como a leitura real, só devolve o que se pediu.</summary>
    /// <param name="pedidas">O que se pediu para ler.</param>
    /// <param name="daHabilitacao">As respostas do formulário da habilitação, quando o envio lido o inclui.</param>
    /// <param name="comVariosValores">As respostas de escolha múltipla.</param>
    internal RespostasLidas Lida(RespostasPedidas pedidas, IReadOnlyDictionary<string, string>? daHabilitacao = null,
        IReadOnlyDictionary<string, string[]>? comVariosValores = null)
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = pedidas.SubitensPorGrupo.ToDictionary(
            static grupo => grupo.Key,
            grupo => (IReadOnlyList<OcorrenciaDeGrupoInscricao>)[.. _pessoas.Where(pessoa => pessoa.Grupo == grupo.Key)
                .Select(pessoa => new OcorrenciaDeGrupoInscricao(pessoa.Pessoa.Id, Pedidas(pessoa.Pessoa.Respostas, grupo.Value))
                {
                    Calculadas = pessoa.Pessoa.Calculadas.Where(calculada => grupo.Value.Contains(calculada.Key)).ToDictionary(StringComparer.Ordinal),
                })],
            StringComparer.Ordinal);
        return new(InscricaoId, 1, FormularioDaInscricao.Reidratar(_versoes[0].Id,
            PreenchimentoDoCandidato.Criar(OpcoesDeCursoDaInscricao.Reidratar(null, null), Pedidas(
                _respostas.Concat((daHabilitacao ?? new Dictionary<string, string>()).Select(static r => KeyValuePair.Create(r.Key, Texto(r.Value))))
                    .Concat((comVariosValores ?? new Dictionary<string, string[]>()).Select(static r => KeyValuePair.Create(r.Key, JsonSerializer.SerializeToElement(r.Value)))), pedidas.Dados), grupos, []),
            CalculadosGravados(pedidas), new Dictionary<string, DefinicaoDaResposta>(), FormulariosDasRespostas.Vazio,
            Gravadas(pedidas, static idade => idade.Referencia)));
    }

    private Dictionary<string, JsonElement> CalculadosGravados(RespostasPedidas pedidas)
    {
        Dictionary<string, JsonElement> gravados = Gravadas(pedidas, static idade => idade.Valor);
        if (_municipioGravado is { } municipio && pedidas.Dados.Contains(MunicipioDeResidencia)) gravados[MunicipioDeResidencia] = municipio;
        return gravados;
    }

    private Dictionary<string, T> Gravadas<T>(RespostasPedidas pedidas, Func<(JsonElement Valor, DateOnly Referencia), T> parte) =>
        _idadesGravadas.Where(idade => pedidas.Dados.Contains(idade.Key))
            .ToDictionary(static idade => idade.Key, idade => parte(idade.Value), StringComparer.Ordinal);

    private static Dictionary<string, JsonElement> Pedidas(IEnumerable<KeyValuePair<string, JsonElement>> respostas, IReadOnlySet<string> pedidas) =>
        respostas.Where(resposta => pedidas.Contains(resposta.Key)).ToDictionary(StringComparer.Ordinal);

    private static JsonElement Texto(string valor) => JsonSerializer.SerializeToElement(valor);
}
