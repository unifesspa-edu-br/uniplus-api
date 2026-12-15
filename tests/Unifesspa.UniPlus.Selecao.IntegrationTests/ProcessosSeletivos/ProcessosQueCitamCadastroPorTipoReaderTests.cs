namespace Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos;

using AwesomeAssertions;

using Unifesspa.UniPlus.Infrastructure.Core.Persistence;
using Unifesspa.UniPlus.Kernel.Domain.CodigosDeContrato;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Selecao.Contracts;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.MotivosDeDecisao;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Readers;
using Unifesspa.UniPlus.Selecao.IntegrationTests.Rascunhos;
using Unifesspa.UniPlus.Selecao.IntegrationTests.TestSupport;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.IntegrationTests.ProcessosSeletivos.ProcessosQueCitamCadastroReaderTests;

public sealed class ProcessosQueCitamCadastroPorTipoReaderTests(ProcessoSeletivoDbFixture fixture) : IClassFixture<ProcessoSeletivoDbFixture>
{
    [Theory]
    [InlineData(CadastroCitadoPorProcesso.Modalidade)]
    [InlineData(CadastroCitadoPorProcesso.TipoDeDocumento)]
    [InlineData(CadastroCitadoPorProcesso.TipoDeFase)]
    [InlineData(CadastroCitadoPorProcesso.BaseLegalDoFada)]
    [InlineData(CadastroCitadoPorProcesso.ReferenciaDemografica)]
    [InlineData(CadastroCitadoPorProcesso.CondicaoDeAtendimento)]
    [InlineData(CadastroCitadoPorProcesso.RecursoDeAtendimento)]
    [InlineData(CadastroCitadoPorProcesso.Unidade)]
    public async Task ListarAsync_PorTipo_ContaSomenteCitantesAtivos(CadastroCitadoPorProcesso cadastro)
    {
        Guid id = Guid.NewGuid();
        string publicado = $"ps-{Guid.NewGuid():N}";
        await PersistirAsync(Criar(cadastro, id, publicado), publicado: true);
        await PersistirAsync(Criar(cadastro, id, $"ps-{Guid.NewGuid():N}"));
        await PersistirAsync(Criar(cadastro, id, $"ps-{Guid.NewGuid():N}"), excluido: true);
        await PersistirAsync(Criar(cadastro, Guid.NewGuid(), $"ps-{Guid.NewGuid():N}"), publicado: true);
        Conferir(await ConsultarAsync(cadastro, id), 1, 1, publicado);
        Conferir(await ConsultarAsync(cadastro, Guid.NewGuid()), 0, 0);
    }

    [Fact]
    public async Task ListarAsync_ModalidadeEmDuasOfertas_ContaProcessoUmaVez()
    {
        Guid id = Guid.NewGuid();
        string nome = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = NovoProcesso(nome);
        processo.DefinirDistribuicaoVagas([Oferta(id, Guid.NewGuid()), Oferta(id, Guid.NewGuid())], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        await PersistirAsync(processo, publicado: true);
        Conferir(await ConsultarAsync(CadastroCitadoPorProcesso.Modalidade, id), 1, 0, nome);
    }

    [Fact]
    public async Task ListarAsync_TipoDeFaseCitadoSomentePorMotivo_IdentificaPublicado()
    {
        Guid tipo = Guid.NewGuid();
        string nome = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = NovoProcesso(nome);
        MotivoDeDecisaoDoProcesso escolha = EscolhaDaFase(tipo).ParaOProcesso(processo.Id);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(processo);
        contexto.Add(escolha);
        await contexto.SaveChangesAsync();
        await PublicarAsync(contexto, processo.Id, publicado: true);
        Conferir(await ConsultarAsync(CadastroCitadoPorProcesso.TipoDeFase, tipo), 1, 0, nome);
    }

    private static MotivoDeDecisaoDoProcesso EscolhaDaFase(Guid tipo)
    {
        ProcessoSeletivo processo = NovoProcesso($"ps-{Guid.NewGuid():N}");
        processo.DefinirCronogramaFases([Fase(tipo, Guid.NewGuid())], [], new([])).IsSuccess.Should().BeTrue();
        MotivoDeDecisao motivo = MotivoDeDecisao.Criar(new CamposDoMotivo(
            TipoMotivoDeDecisao.HomologacaoDasInscricoes.Codigo(), "MOTIVO_TESTE", "Motivo de teste", null,
            SentidoDoMotivo.Desfavoravel)).Value!;
        return EscolhaDosMotivos.Incluir(new InclusaoDeMotivo(processo, LugarDaDecisao.DaFase(tipo), [], motivo)).Value!;
    }

    [Fact]
    public async Task ListarAsync_UnidadeResponsavelDaFase_IdentificaPublicado()
    {
        Guid unidade = Guid.NewGuid();
        string nome = $"ps-{Guid.NewGuid():N}";
        ProcessoSeletivo processo = NovoProcesso(nome);
        processo.DefinirCronogramaFases([Fase(Guid.NewGuid(), unidade)], [], new([])).IsSuccess.Should().BeTrue();
        await PersistirAsync(processo, publicado: true);
        Conferir(await ConsultarAsync(CadastroCitadoPorProcesso.Unidade, unidade), 1, 0, nome);
    }

    [Fact]
    public async Task ListarAsync_RascunhoDaUnidadeSemProcesso_ContaSemIdentificar()
    {
        Guid unidade = Guid.NewGuid();
        await RascunhosSemeadosParaTeste.SemearRascunhoAsync(fixture, unidade);
        Conferir(await ConsultarAsync(CadastroCitadoPorProcesso.Unidade, unidade), 0, 1);
    }

    [Fact]
    public async Task ListarAsync_RascunhoDaUnidadeComMesmoProcesso_ContaUmaVez()
    {
        Guid unidade = Guid.NewGuid();
        Guid id = await RascunhosSemeadosParaTeste.SemearRascunhoAsync(fixture, unidade);
        ProcessoSeletivo modelo = NovoProcesso($"ps-{Guid.NewGuid():N}", unidade);
        ProcessoSeletivo processo = ProcessoSeletivo.NascerDoDocumentoDoRascunho(id, unidade, modelo.Declaracao());
        await PersistirAsync(processo);
        Conferir(await ConsultarAsync(CadastroCitadoPorProcesso.Unidade, unidade), 0, 1);
    }

    private static ProcessoSeletivo Criar(CadastroCitadoPorProcesso cadastro, Guid id, string nome)
    {
        ProcessoSeletivo p = NovoProcesso(nome, cadastro == CadastroCitadoPorProcesso.Unidade ? id : null);
        switch (cadastro)
        {
            case CadastroCitadoPorProcesso.Modalidade:
            case CadastroCitadoPorProcesso.ReferenciaDemografica:
                p.DefinirDistribuicaoVagas([Oferta(cadastro == CadastroCitadoPorProcesso.Modalidade ? id : Guid.NewGuid(), cadastro == CadastroCitadoPorProcesso.ReferenciaDemografica ? id : Guid.NewGuid())], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue(); break;
            case CadastroCitadoPorProcesso.TipoDeDocumento: DefinirDocumento(p, id); break;
            case CadastroCitadoPorProcesso.TipoDeFase: p.DefinirCronogramaFases([Fase(id, Guid.NewGuid())], [], new([])).IsSuccess.Should().BeTrue(); break;
            case CadastroCitadoPorProcesso.BaseLegalDoFada: DefinirFada(p, id); break;
            case CadastroCitadoPorProcesso.CondicaoDeAtendimento: case CadastroCitadoPorProcesso.RecursoDeAtendimento: DefinirAtendimento(p, cadastro, id); break;
        }
        return p;
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(Guid modalidade, Guid demografia) => ConfiguracaoDistribuicaoVagas.Criar(Guid.NewGuid(),
        new DistribuicaoDeVagasDeclarada
        {
            VagasOfertadasBase = 60,
            PercentualDaReservaLegal = 0.75m,
            RegraDeDistribuicao = ExemploDeProcessoSeletivo.Regra(RegraDeDistribuicaoDeVagas.Lei12711.Codigo(), '7'),
            RegraDeAjuste = ExemploDeProcessoSeletivo.Regra(RegraDeAjusteDaDistribuicaoDeVagas.AjusteDoTotalPeloArtigo11.Codigo(), '0'),
            ReferenciaDemografica = ReferenciaReservaDemograficaSnapshot.Criar(demografia, "2022", 79m, 1.5m, 8.5m, "Censo 2022").Value!,
            Modalidades = [ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da("AC", NaturezaLegalModalidade.Ampla, ComposicaoVagasModalidade.RestanteDasVagasOfertadas) with { Id = modalidade, RegraRemanejamento = null, BaseLegal = "Lei 12.711/2012" }).Value!, .. ExemploDeProcessoSeletivoVagas.ModalidadesFederais()],
        }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static FaseCronograma Fase(Guid tipo, Guid unidade) => FaseCronograma.Criar(ChaveLocal.Criar("fase").Value!,
        OrigensDoTipoDeFaseDeTeste.Da(tipo, "ANALISE_DOCUMENTAL", OrigemDataFase.NaExecucao, false, false, true, false),
        new DecisoesDeCronogramaDaFase(1, null, null, new UnidadeResponsavelSnapshot(unidade, "CEPS", "CEPS", "Centro")),
        new PublicacoesDaFase([], null), []).Value!;

    private static void DefinirDocumento(ProcessoSeletivo processo, Guid id)
    {
        FaseCronograma fase = Fase(Guid.NewGuid(), Guid.NewGuid());
        processo.DefinirCronogramaFases([fase], [], new([])).IsSuccess.Should().BeTrue();
        DocumentoExigido documento = DocumentoExigido.Criar(ChaveLocal.Criar("identidade").Value!,
            new DocumentoExigidoDeclarado(new CopiaDoTipoDeDocumento(id, "IDENTIDADE", "Identidade", "PESSOAL", ProtecaoDoDocumentoDeTeste.Pessoal),
                new MomentoDaExigencia(fase.Id, null, FormulariosDoProcessoDeTeste.Codigo(FormulariosDoProcessoDeTeste.Inscricao)),
                new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []), new IndeferimentoDoDocumento(true, null, []),
                RequisitosDoDocumentoDeTeste.Com(FormatosPermitidos.Criar(true, null).Value!), null)).Value!;
        processo.DefinirDocumentosExigidosNosFormulariosMinimos([RegraDeComprovacao.CriarRegraDeDocumento(documento, 0).Value!]).IsSuccess.Should().BeTrue();
    }

    private static void DefinirFada(ProcessoSeletivo processo, Guid id) => processo.DefinirFada(true,
        ConfiguracaoDoFada.Criar(ExemploDeProcessoSeletivo.Regra(RegraDoFada.Multiplicativo.Codigo(), 'b'), 1.2m, null, null,
            new BaseLegalCongelada(id, "PORTARIA", "PORTARIA", "Portaria", "Inclusão regional", [("1504208", "Marabá", "PA")])).Value!).IsSuccess.Should().BeTrue();

    private static void DefinirAtendimento(ProcessoSeletivo processo, CadastroCitadoPorProcesso cadastro, Guid id) =>
        processo.DefinirAtendimentoEspecializado(AtendimentoEspecializado.Criar(
            cadastro == CadastroCitadoPorProcesso.CondicaoDeAtendimento ? [CondicaoOfertada.Criar(id, "LACTANTE", "Lactante")] : [],
            cadastro == CadastroCitadoPorProcesso.RecursoDeAtendimento ? [RecursoOfertado.Criar(id, "LEDOR", "Ledor")] : [], []).Value!).IsSuccess.Should().BeTrue();

    private async Task PersistirAsync(ProcessoSeletivo processo, bool publicado = false, bool excluido = false)
    {
        if (excluido) processo.MarkAsDeleted("teste", DateTimeOffset.UtcNow);
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        contexto.Add(processo);
        await contexto.SaveChangesAsync();
        await PublicarAsync(contexto, processo.Id, publicado);
    }

    private async Task<ProcessosQueCitamCadastro> ConsultarAsync(CadastroCitadoPorProcesso cadastro, Guid id)
    {
        await using UniPlusDbContext contexto = fixture.CreateDbContext();
        return await new ProcessosQueCitamCadastroReader(contexto).ListarAsync(cadastro, id, 10);
    }

    private static void Conferir(ProcessosQueCitamCadastro resultado, int publicados, int naoPublicados, params string[] nomes)
    {
        resultado.Total.Should().Be(publicados + naoPublicados);
        resultado.TotalDeJaPublicados.Should().Be(publicados);
        resultado.NaoPublicados.Should().Be(naoPublicados);
        resultado.JaPublicadosListados.Should().Equal(nomes);
    }
}
