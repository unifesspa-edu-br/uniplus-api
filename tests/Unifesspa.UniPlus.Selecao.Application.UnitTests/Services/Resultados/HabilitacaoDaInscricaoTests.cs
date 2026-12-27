namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Resultados;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Ingresso.Contracts;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Resultados;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Application.Services.Resultados;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Services.Recursos;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Bancas.AnaliseDosDocumentos;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Publicacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed partial class HabilitacaoDaInscricaoTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_ParecerPublicado_RetornaDecisaoEMotivo(bool deferida)
    {
        Cenario cenario = new();
        cenario.Parecer(deferida);

        AnaliseDaHabilitacao analise = (await cenario.Listar()).Single().Analises.Single();

        analise.Deferida.Should().Be(deferida);
        analise.BancaId.Should().NotBeNull();
        analise.Motivos.Should().ContainSingle().Which.Codigo.Should().Be("NOTA_ABAIXO_DA_MINIMA");
        analise.Motivos.Single().ItensDoEdital.Should().Equal("9.3");
        analise.Motivos.Single().Texto.Should().Be("Fundamentação.");
    }

    [Fact]
    public async Task Listar_SemEnvio_RetornaTodosOsMotivosDaFaseEmOrdem()
    {
        Cenario cenario = new();
        cenario.SemEnvio("Z_FALTA");
        cenario.SemEnvio("A_FALTA");

        AnaliseDaHabilitacao analise = (await cenario.Listar()).Single().Analises.Single();

        analise.Assunto.Should().Be(TipoDeBanca.AnaliseDocumental);
        analise.Deferida.Should().BeFalse();
        analise.BancaId.Should().BeNull();
        analise.Motivos.Select(static motivo => motivo.Codigo).Should().Equal("A_FALTA", "Z_FALTA");
        analise.Motivos.Should().OnlyContain(static motivo => motivo.ItensDoEdital.Count == 0 && motivo.Texto == null);
    }

    [Fact]
    public async Task Listar_SemEnvioComMotivoNaEtapa_RetornaMotivoUmaVez()
    {
        Cenario cenario = new();
        cenario.SemEnvioNaEtapa("FALTA_DE_ENVIO");
        cenario.SemEnvio("FALTA_DE_ENVIO");
        AnaliseDaHabilitacao analise = (await cenario.Listar()).Single().Analises.Single();
        analise.Motivos.Select(static motivo => motivo.Codigo).Should().Equal("FALTA_DE_ENVIO");
    }

    [Fact]
    public async Task Listar_SemEnvioComMotivoSomenteNaEtapa_RetornaMotivo()
    {
        Cenario cenario = new();
        cenario.SemEnvioNaEtapa("FALTA_NA_ETAPA");
        AnaliseDaHabilitacao analise = (await cenario.Listar()).Single().Analises.Single();
        analise.Motivos.Single().Codigo.Should().Be("FALTA_NA_ETAPA");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listar_DocumentoDeFamiliarNaoAceito_IdentificaDocumentoEPessoa(bool deferida)
    {
        Cenario cenario = new();
        await cenario.ParecerComDocumentoDaFamilia(deferida);
        MotivoNoResultadoDto motivo = (await cenario.Listar()).Single().Analises.Single().Motivos.Single();
        motivo.Documento!.Exigencia.Should().Be("Comprovante de renda da família");
        motivo.Documento.Pessoa.Should().Be(HabilitacaoDoRecurso.NomeInventado);
    }

    [Fact]
    public async Task Listar_SemMotivoDaFaltaDeEnvio_RetornaOrigemSemEnvio()
    {
        Cenario cenario = new();

        AnaliseDaHabilitacao analise = (await cenario.Listar()).Single().Analises.Single();

        MotivoNoResultadoDto motivo = analise.Motivos.Should().ContainSingle().Subject;
        motivo.Codigo.Should().Be(OrigemDoResultadoDaAvaliacao.SemEnvio.Codigo());
        motivo.Descricao.Should().Be(OrigemDoResultadoDaAvaliacao.SemEnvio.Rotulo());
        motivo.ItensDoEdital.Should().BeEmpty();
        motivo.Texto.Should().BeNull();
        analise.BancaId.Should().BeNull();
    }

    [Fact]
    public async Task Listar_OutraInscricao_NaoRetornaResultados()
    {
        Cenario cenario = new();

        IReadOnlyList<HabilitacaoPublicada> resultado = await cenario.Listar(Guid.NewGuid());

        resultado.Should().BeEmpty();
        await cenario.Pareceres.DidNotReceiveWithAnyArgs().ListarAsync(default!, default);
    }

    [Fact]
    public async Task Listar_ChamadaExcluida_MantemResultadoPublicado()
    {
        Cenario cenario = new();
        cenario.SemEnvio("FALTA_DE_ENVIO");
        cenario.ExcluirChamada();

        IReadOnlyList<HabilitacaoPublicada> resultados = await cenario.Listar();

        resultados.Should().ContainSingle().Which.Analises.Single().Motivos.Single().Codigo.Should().Be("FALTA_DE_ENVIO");
    }

    [Fact]
    public async Task Listar_DuasChamadas_UsaOsMotivosDeCadaVersao()
    {
        Cenario cenario = new();
        cenario.SemEnvio("PRIMEIRA");
        Guid segundaVersao = cenario.AdicionarSegundaChamada();

        IReadOnlyList<HabilitacaoPublicada> resultados = await cenario.Listar();

        resultados.Select(static resultado => resultado.ChamadaNumero).Should().Equal(1, 2);
        resultados[1].VersaoConfiguracaoId.Should().Be(segundaVersao);
        resultados.Select(static resultado => resultado.Analises.Single().Motivos.Single().Codigo).Should().Equal("PRIMEIRA", "SEGUNDA");
    }

    [Theory]
    [InlineData(true, "DEFERIDA")]
    [InlineData(false, "INDEFERIDA")]
    public async Task Consultar_ParecerPublicado_IncluiAnaliseNaLista(bool deferida, string situacao)
    {
        Cenario cenario = new();
        cenario.Parecer(deferida);
        ResultadoDaInscricaoDto resultado = (await cenario.Consultar()).Value!.Single();
        resultado.Participou.Should().BeNull();
        resultado.Cursos.Should().BeEmpty();
        resultado.Parecer.Should().BeNull();
        resultado.Responsavel!.Banca.Should().BeNull();
        resultado.Responsavel.Unidade.Should().NotBeNull();
        resultado.Habilitacao!.Analises.Single().Situacao.Codigo.Should().Be(situacao);
        resultado.Habilitacao.Analises.Single().Banca.Should().NotBeNull();
        resultado.Habilitacao.Analises.Single().Motivos.Single().Documento.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_SemEnvio_IncluiMotivoSemBancaNemDocumento()
    {
        Cenario cenario = new();
        AnaliseNoResultadoDto analise = (await cenario.Consultar()).Value!.Single().Habilitacao!.Analises.Single();
        analise.Situacao.Codigo.Should().Be("INDEFERIDA");
        analise.Banca.Should().BeNull();
        analise.Motivos.Single().Codigo.Should().Be(OrigemDoResultadoDaAvaliacao.SemEnvio.Codigo());
        analise.Motivos.Single().Documento.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_ClassificacaoEChamada_OrdenaPelaPublicacao()
    {
        Cenario cenario = new();
        cenario.PublicarClassificacao();
        IReadOnlyList<ResultadoDaInscricaoDto> resultados = (await cenario.Consultar()).Value!;
        resultados.Should().HaveCount(2);
        resultados[0].Habilitacao.Should().BeNull();
        resultados[1].Habilitacao!.ChamadaNumero.Should().Be(1);
    }

    [Fact]
    public async Task Consultar_HabilitacaoCorrigida_ExibeUltimoAto()
    {
        Cenario cenario = new();
        Guid correcao = cenario.Corrigir();
        ResultadoDaInscricaoDto resultado = (await cenario.Consultar()).Value!.Single();
        resultado.Publicacao.AtoId.Should().Be(correcao);
        resultado.Publicacao.PublicadoEm.Should().Be(CenarioDosResultados.PublicadoEm);
    }

    private sealed partial class Cenario
    {
        private readonly CenarioDosResultados _base = new();
        private readonly IResultadosDasAvaliacoesRepository _resultados = Substitute.For<IResultadosDasAvaliacoesRepository>();
        private readonly IAtoDoProcessoRepository _atos = Substitute.For<IAtoDoProcessoRepository>();
        private readonly IChamadasPublicadasReader _chamadas = Substitute.For<IChamadasPublicadasReader>();
        private readonly List<MotivoDeDecisaoDoProcesso> _motivos = [];
        private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();
        private readonly FaseCronograma _fase;
        private readonly AtoDoProcesso _ato;
        private readonly List<EtapaProcesso> _etapas = [];
        private readonly Dictionary<string, MotivoDeDecisao> _cadastros = new(StringComparer.Ordinal);
        private IntegrantesDaFamiliaNaChamada? _integrantes;

        internal Cenario(bool publicarEtapa = false)
        {
            _fase = ConfiguracaoDaHabilitacaoNoTeste.Fase();
            if (publicarEtapa) _etapas.Add(ConfiguracaoDaHabilitacaoNoTeste.Etapa("primeira"));
            _base.Edital.Ajustar(_base.Versao.Id, configuracao => ConfiguracaoDaHabilitacaoNoTeste.Com(configuracao, _fase, _etapas));
            _codecs.LeAVersao(Arg.Any<string>()).Returns(true);
            _codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(_ => _base.Edital.Reidratar(_base.Versao));
            Guid chamadaId = Guid.NewGuid();
            _ato = MontarAtoDaHabilitacao(publicarEtapa, chamadaId);
            _base.AdicionarAto(_ato);
            Preparar(chamadaId);
        }

        private AtoDoProcesso MontarAtoDaHabilitacao(bool publicarEtapa, Guid chamadaId)
        {
            IdentidadeDoItemDoEdital item = publicarEtapa
                ? IdentidadeDoItemDoEdital.DaEtapa(_etapas[0], _etapas[0].Produtos.Single())
                : IdentidadeDoItemDoEdital.DaFase(_fase, _fase.Produtos.Single());
            PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Original(item, 1, contexto: new(chamadaId, _base.Versao.Id));
            return AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.NewGuid(), _base.ProcessoId, "RESULTADO", "Resultado", null,
                new DateOnly(2026, 1, 1), "Responsável", "unidade", "processo", Guid.NewGuid(), [], publicacao, null, null),
                CenarioDosResultados.PublicadoEm).Value!;
        }

        internal IPareceresPublicadosDaInscricao Pareceres { get; } = Substitute.For<IPareceresPublicadosDaInscricao>();

        internal void PublicarClassificacao() => _base.Publicar(CenarioDosResultados.Classificacao,
            PapelDaPublicacaoPrevista.Preliminar, CenarioDosResultados.PublicadoEm.AddDays(1));

        internal void PublicarClassificacaoNaMesmaData() => _base.CalculoDiz(
            _base.Publicar(CenarioDosResultados.Classificacao, PapelDaPublicacaoPrevista.Preliminar, CenarioDosResultados.PublicadoEm),
            SituacaoNoCurso.Classificada);

        internal Guid Corrigir()
        {
            AtoDoProcesso correcao = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.NewGuid(), _base.ProcessoId, "RESULTADO",
                "Resultado", null, new DateOnly(2026, 1, 1), "Responsável", "unidade", "processo", Guid.NewGuid(), [],
                null, _ato.Id, "Correção"), CenarioDosResultados.PublicadoEm.AddDays(1)).Value!;
            _atos.ListarDoProcessoAsync(_base.ProcessoId, Arg.Any<CancellationToken>()).Returns([_ato, correcao]);
            _base.AdicionarAto(correcao);
            return correcao.Id;
        }

        internal void Parecer(bool deferida)
        {
            Guid bancaId = Guid.Parse("01a26286-9fcc-730c-843b-cc628dda705d");
            FaseCronograma fase = CenarioDosResultados.Fase(_base.Configuracao, "HOMOLOGACAO_INSCRICOES");
            MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(),
                "NOTA_ABAIXO_DA_MINIMA", "Nota abaixo da mínima exigida.", null, SentidoDoMotivo.Desfavoravel)).Value!;
            _motivos.Add(MotivoDeDecisaoDoProcesso.Copiar(_base.ProcessoId, LugarDaDecisao.DaFase(fase.TipoFaseOrigemId), origem, 1, null));
            Pareceres.ListarAsync(Arg.Any<IReadOnlyList<ResultadoPublicadoDaAvaliacao>>(), Arg.Any<CancellationToken>())
                .Returns([new(bancaId, deferida, [new(origem.Id, ["9.3"], "Fundamentação.")])]);
        }

        internal async Task ParecerComDocumentoDaFamilia(bool deferida)
        {
            HabilitacaoDoRecurso habilitacao = _habilitacao = new(nomeIdentificador: true);
            _codecs.Reidratar(Arg.Any<VersaoConfiguracao>()).Returns(_ => habilitacao.Reidratar(_base.Versao));
            _ = habilitacao.Provedores(_base.Inscricao);
            ConvocacaoView convocacao = (await habilitacao.Convocacoes.DaInscricaoAsync(_base.Inscricao.Id, CancellationToken.None)).Single();
            habilitacao.Convocacoes.DaInscricaoAsync(_base.Inscricao.Id, Arg.Any<CancellationToken>())
                .Returns([convocacao with { ChamadaId = _ato.OcorrenciaDaPublicacao!.ChamadaId!.Value }]);
            _integrantes = new(habilitacao.Convocacoes, habilitacao.Envios, habilitacao.Comprovantes);
            _motivos.AddRange((await habilitacao.Motivos.ListarDaVersaoPublicadaAsync(_base.ProcessoId, 1, CancellationToken.None))!);
            Guid banca = habilitacao.Reidratar(_base.Versao).Value!.Configuracao.Cronograma.CronogramaFases[^1].BancasRequeridas.Single().Id;
            RegistrarDocumentoDaFamilia(deferida, banca, habilitacao.MotivoId);
        }

        private void RegistrarDocumentoDaFamilia(bool deferida, Guid banca, Guid motivo)
        {
            ConteudoDoItemDoParecer conteudo = new(Guid.NewGuid(), ResultadoDoItemDoParecer.NaoAceito, motivo, [], null, new(0, null))
            { DataDeEmissao = null, DataDeVencimento = null };
            Pareceres.ListarAsync(Arg.Any<IReadOnlyList<ResultadoPublicadoDaAvaliacao>>(), Arg.Any<CancellationToken>())
                .Returns([new(banca, deferida,
                    [new(motivo, [], null, new(HabilitacaoDoRecurso.RendaDaFamilia, HabilitacaoDoRecurso.PrimeiraPessoa, conteudo))])]);
        }

        internal void SemEnvio(string codigo)
        {
            MotivoDeDecisao origem = CadastroDaFaltaDeEnvio(codigo);
            _motivos.Add(MotivoDeDecisaoDoProcesso.Copiar(_base.ProcessoId, LugarDaDecisao.DaFase(_fase.TipoFaseOrigemId), origem, 1, null));
        }

        internal void SemEnvioNaEtapa(string codigo)
        {
            EtapaProcesso etapa = ConfiguracaoDaHabilitacaoNoTeste.Etapa("segunda");
            _etapas.Add(etapa);
            MotivoNaEtapa(codigo, etapa);
        }

        internal void MotivoNaEtapaPublicada(string codigo) => MotivoNaEtapa(codigo, _etapas[0]);

        private void MotivoNaEtapa(string codigo, EtapaProcesso etapa)
        {
            MotivoDeDecisao origem = CadastroDaFaltaDeEnvio(codigo);
            _motivos.Add(MotivoDeDecisaoDoProcesso.Copiar(_base.ProcessoId, LugarDaDecisao.DaEtapa(etapa.Id), origem, 1, null));
        }

        // O cadastro não repete código: o mesmo motivo é o que se escolhe em mais de um lugar.
        private MotivoDeDecisao CadastroDaFaltaDeEnvio(string codigo)
        {
            if (!_cadastros.TryGetValue(codigo, out MotivoDeDecisao? cadastro))
                _cadastros[codigo] = cadastro = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), codigo,
                    "Documentos não enviados", SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo(), SentidoDoMotivo.Desfavoravel)).Value!;
            return cadastro;
        }

        internal void ExcluirChamada()
        {
            DateTimeOffset instante = CenarioDosResultados.PublicadoEm;
            _chamadas.DoProcessoAsync(_base.ProcessoId, Arg.Any<CancellationToken>()).Returns([
                new(_ato.OcorrenciaDaPublicacao!.ChamadaId!.Value, 1, _fase.Chave.Valor, _base.Versao.Id, instante, instante, instante, true)]);
        }

        internal Guid AdicionarSegundaChamada()
        {
            VersaoConfiguracao anterior = _base.Versao;
            DocumentoCongelado documento = new(anterior.ConfiguracaoCongeladaCanonica, anterior.SchemaVersion, anterior.AlgoritmoHash, anterior.AtoCriadorHash);
            VersaoConfiguracao versao = VersaoConfiguracao.Suceder(anterior, documento, Guid.NewGuid(), "usuario-ficticio", CenarioDosResultados.PublicadoEm);
            _base.Processos.ObterVersaoDoProcessoAsync(_base.ProcessoId, versao.Id, Arg.Any<CancellationToken>()).Returns(versao);
            PrepararSegundaChamada(versao.Id);
            PrepararMotivoDaSegundaVersao();
            return versao.Id;
        }

        private void PrepararSegundaChamada(Guid versaoId)
        {
            Guid chamadaId = Guid.NewGuid();
            PublicacaoDoItemDoEdital publicacao = PublicacaoDoItemDoEdital.Original(_ato.PublicacaoComContexto!.Item, 1, contexto: new(chamadaId, versaoId));
            AtoDoProcesso ato = AtoDoProcesso.Registrar(new NovoAtoDoProcesso(Guid.NewGuid(), _base.ProcessoId, "RESULTADO", "Resultado", null,
                new DateOnly(2026, 1, 1), "Responsável", "unidade", "processo", Guid.NewGuid(), [], publicacao, null, null),
                CenarioDosResultados.PublicadoEm).Value!;
            _atos.ListarDoProcessoAsync(_base.ProcessoId, Arg.Any<CancellationToken>()).Returns([_ato, ato]);
            _resultados.ListarDaInscricaoAsync(_base.ProcessoId, _base.Inscricao.Id, Arg.Any<CancellationToken>()).Returns([
                new(_ato.Id, _base.Inscricao.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, null),
                new(ato.Id, _base.Inscricao.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, null)]);
            PrepararChamadas(chamadaId, versaoId);
        }

        private void PrepararMotivoDaSegundaVersao()
        {
            MotivoDeDecisao origem = MotivoDeDecisao.Criar(new CamposDoMotivo(TipoMotivoDeDecisao.AnaliseDocumental.Codigo(), "SEGUNDA",
                "Documentos não enviados", SubclassificacaoDaAnaliseDocumental.SemEnvio.Codigo(), SentidoDoMotivo.Desfavoravel)).Value!;
            MotivoDeDecisaoDoProcesso motivo = MotivoDeDecisaoDoProcesso.Copiar(_base.ProcessoId, LugarDaDecisao.DaFase(_fase.TipoFaseOrigemId), origem, 2, null);
            _base.Motivos.ListarDaVersaoPublicadaAsync(_base.ProcessoId, 2, Arg.Any<CancellationToken>()).Returns([motivo]);
        }

        private void PrepararChamadas(Guid chamadaId, Guid versaoId)
        {
            DateTimeOffset instante = CenarioDosResultados.PublicadoEm;
            _chamadas.DoProcessoAsync(_base.ProcessoId, Arg.Any<CancellationToken>()).Returns([
                new(_ato.OcorrenciaDaPublicacao!.ChamadaId!.Value, 1, _fase.Chave.Valor, _base.Versao.Id, instante, instante, instante, false),
                new(chamadaId, 2, _fase.Chave.Valor, versaoId, instante, instante, instante, false)]);
        }

        internal async Task<IReadOnlyList<HabilitacaoPublicada>> Listar(Guid? inscricao = null) => await new HabilitacaoDaInscricao(
            _resultados, Pareceres, _chamadas, Integrantes()).ListarAsync(_base.ProcessoId, inscricao ?? _base.Inscricao.Id,
                await _atos.ListarDoProcessoAsync(_base.ProcessoId, CancellationToken.None),
                new(_base.ProcessoId, new ConfiguracaoVigenteDoProcesso(_base.Processos, _codecs), _base.Motivos, []), CancellationToken.None);

        internal IAtoDoProcessoRepository Atos => _base.Atos;

        internal Guid ProcessoId => _base.ProcessoId;

        internal IProcessoSeletivoRepository Processos => _base.Processos;

        internal Guid VersaoId => _base.Versao.Id;

        internal Task<Result<IReadOnlyList<ResultadoDaInscricaoDto>>> Consultar()
        {
            _base.Habilitacao = new(_resultados, Pareceres, _chamadas, Integrantes());
            return _base.Consultar();
        }

        private IntegrantesDaFamiliaNaChamada Integrantes() => _integrantes ?? new(
            Substitute.For<IConvocacaoReader>(), Substitute.For<ILeitorDosEnviosDasInscricoes>(),
            Substitute.For<IComprovanteDaInscricaoRepository>());

        private void Preparar(Guid chamadaId)
        {
            ResultadoPublicadoDaAvaliacao linha = new(_ato.Id, _base.Inscricao.Id, OrigemDoResultadoDaAvaliacao.SemEnvio, null);
            _resultados.ListarDaInscricaoAsync(_base.ProcessoId, _base.Inscricao.Id, Arg.Any<CancellationToken>()).Returns([linha]);
            _atos.ListarDoProcessoAsync(_base.ProcessoId, Arg.Any<CancellationToken>()).Returns([_ato]);
            _chamadas.DoProcessoAsync(_base.ProcessoId, Arg.Any<CancellationToken>()).Returns([new(chamadaId, 1, _fase.Chave.Valor,
                _base.Versao.Id, CenarioDosResultados.PublicadoEm, CenarioDosResultados.PublicadoEm, CenarioDosResultados.PublicadoEm, false)]);
            Pareceres.ListarAsync(Arg.Any<IReadOnlyList<ResultadoPublicadoDaAvaliacao>>(), Arg.Any<CancellationToken>())
                .Returns([new(null, false, [], OrigemDoResultadoDaAvaliacao.SemEnvio)]);
            _base.Motivos.ListarDaVersaoPublicadaAsync(_base.ProcessoId, Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(_motivos);
        }
    }
}
