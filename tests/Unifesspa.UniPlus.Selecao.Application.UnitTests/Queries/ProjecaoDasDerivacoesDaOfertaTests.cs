namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Queries;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Configuracao.Contracts;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Leituras;
using Unifesspa.UniPlus.Regras.Services;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.Queries.ProcessosSeletivos;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Vagas;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class ProjecaoDasDerivacoesDaOfertaTests
{
    [Fact]
    public void Projetar_SomenteAmplaConcorrencia_ExibeModalidadeComSuaRegra()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("Processo", OrigemCandidatos.ImportacaoExterna);
        processo.DefinirDistribuicaoVagas([ProcessoSeletivoConformeBuilder.DistribuicaoAmplaConcorrencia()],
            DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();

        ProcessoSeletivoDto dto = ProjecaoDoProcessoSeletivo.Projetar(processo, QuantidadesDeTeste.Nenhuma);

        dto.RegrasDerivacao.Should().BeEmpty();
        dto.DerivacoesDaOferta.Should().ContainSingle().Which.CodigoDado.Should().Be("MODALIDADE");
        dto.DerivacoesDaOferta[0].Regras.Should().ContainSingle();
    }

    [Fact]
    public void Projetar_SemModalidadeOfertada_NaoExibeDerivacoesDaOferta()
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("Processo", OrigemCandidatos.ImportacaoExterna);

        ProjecaoDoProcessoSeletivo.Projetar(processo, QuantidadesDeTeste.Nenhuma).DerivacoesDaOferta.Should().BeEmpty();
    }

    [Fact]
    public void ProjetarIdentificacao_ComOferta_NaoExibeDerivacoesDaOferta()
    {
        ProcessoSeletivo processo = ProcessoSeletivoConformeBuilder.Criar("Processo");

        ProjecaoDoProcessoSeletivo.ProjetarIdentificacao(processo, new LocalidadeRegenteDto("", "", ""))
            .DerivacoesDaOferta.Should().BeEmpty();
    }
    [Fact]
    public void Projetar_ComCotaERegraQueCitaOpcao_ExibeDerivacoesEmOrdemOrdinal()
    {
        ProcessoSeletivo processo = ProcessoComCota(citaOpcao: true);
        ProcessoSeletivoDto dto = ProjecaoDoProcessoSeletivo.Projetar(processo,
            QuantidadesDeTeste.DeUmValor([.. DadosCitadosNoProcesso.De(processo)]));

        dto.RegrasDerivacao.Should().BeEmpty();
        dto.DerivacoesDaOferta.Select(static d => d.CodigoDado)
            .Should().Equal("EGRESSO_ESCOLA_PUBLICA", "MODALIDADE", "OPTOU_PELAS_COTAS_DA_LEI");
        dto.DerivacoesDaOferta.Should().OnlyContain(static d => d.Regras.Count > 0);
    }

    [Fact]
    public void Projetar_ComCotaSemRegraQueCitaOpcao_ExibeSomenteModalidade()
    {
        ProcessoSeletivo processo = ProcessoComCota(citaOpcao: false);

        ProjecaoDoProcessoSeletivo.Projetar(processo, QuantidadesDeTeste.Nenhuma).DerivacoesDaOferta
            .Select(static d => d.CodigoDado).Should().Equal("MODALIDADE");
    }

    [Fact]
    public void Projetar_EgressoConfigurado_ApresentaSomenteNasRegrasConfiguradas()
    {
        ProcessoSeletivo processo = ProcessoComCota(citaOpcao: true);
        ConfiguracaoDerivacaoDado configurada = ConfiguracaoDerivacaoDado.Criar(
            OrigemEscolar.DadoEgresso, [RegraDerivacaoConfigurada.Criar(0, null, null).Value!]).Value!;
        processo.DefinirRegrasDerivacao([configurada]).IsSuccess.Should().BeTrue();

        ProcessoSeletivoDto dto = ProjecaoDoProcessoSeletivo.Projetar(processo,
            QuantidadesDeTeste.DeUmValor([.. DadosCitadosNoProcesso.De(processo)]));

        dto.RegrasDerivacao.Should().ContainSingle().Which.CodigoDado.Should().Be(OrigemEscolar.DadoEgresso);
        dto.DerivacoesDaOferta.Select(static d => d.CodigoDado).Should().Equal("MODALIDADE", "OPTOU_PELAS_COTAS_DA_LEI");
    }

    [Fact]
    public void Projetar_VersaoAntigaSemMetadados_ResolveAsRegrasFixas()
    {
        ProcessoSeletivo processo = ProcessoComCota(citaOpcao: true);
        QuantidadesDosDadosCitados quantidades = QuantidadesDosDadosDoProcesso.DaVersao(VersaoAntiga(processo));

        ProcessoSeletivoDto dto = ProjecaoDoProcessoSeletivo.Projetar(processo, quantidades);

        dto.DerivacoesDaOferta.Select(static d => d.CodigoDado)
            .Should().Equal("EGRESSO_ESCOLA_PUBLICA", "MODALIDADE", "OPTOU_PELAS_COTAS_DA_LEI");
        foreach (string dado in DadosCitadosNoProcesso.De(processo))
        {
            FluentActions.Invoking(() => quantidades.Operador(dado, Operador.Igual)).Should().NotThrow();
        }
    }

    [Fact]
    public void DaVersao_QuantidadeCongelada_PrevaleceSobreRegraFixa()
    {
        EnvelopeReidratado antiga = VersaoAntiga(ProcessoComCota(citaOpcao: true));
        string dado = OrigemEscolar.DependenciasDoEgresso[0];
        MetadadoDadoCongelado metadado = new(dado, TipoDoDado.Opcao, OrigemDado.Declarado,
            QuantidadeDeValores.VariosValores, "INSCRICAO", "CAMPO_FORMULARIO:TESTE", null, null);
        EnvelopeReidratado versao = new(antiga.Configuracao, antiga.Dados, antiga.HashDocumento, antiga.FusoHorario,
            antiga.Retificacao, antiga.Conformidade, antiga.DadosDeCatalogo with
            { MetadadosDadosCongelados = new Dictionary<string, MetadadoDadoCongelado> { [dado] = metadado } });

        QuantidadesDosDadosDoProcesso.DaVersao(versao).Operador(dado, Operador.Igual)
            .Should().Be(OperadoresDoDado.ComRotulo(Operador.Igual, QuantidadeDeValores.VariosValores));
    }

    private static EnvelopeReidratado VersaoAntiga(ProcessoSeletivo processo)
    {
        IReadOnlyDictionary<string, DadoDerivadoCongelado> derivados = new Dictionary<string, DadoDerivadoCongelado>(StringComparer.Ordinal)
        {
            [OpcaoPelasCotasDaLei.Dado] = new(OpcaoPelasCotasDaLei.Dado, "Opção", "Opção", null,
                TipoDoDado.SimOuNao, QuantidadeDeValores.ValorUnico, "PESSOAL", "CUMPRIMENTO_OBRIGACAO_LEGAL", "Inscrição"),
        };
        return new EnvelopeReidratado(ConfiguracaoPublicadaDeTeste.DoProcesso(processo),
            DadosEdital.Criar("001/2026", DivulgacaoDeTeste.InicioDoPeriodo, DivulgacaoDeTeste.FimDoPeriodo,
                new Guid("01a0d640-0000-7000-8000-000000000b02")).Value!, new string('a', 64), "America/Belem", null, null,
            new DadosDeCatalogoDaConfiguracaoPublicada(DadosDerivadosCongelados: derivados));
    }

    [Fact]
    public void Resolver_ImportacaoExternaComCota_CongelaTodosOsDadosCitadosNaoColetados()
    {
        ProcessoSeletivo processo = ProcessoComCota(citaOpcao: true);
        Dictionary<string, DadoCandidatoView> catalogo = CatalogoDosCitados(processo);

        Result<IReadOnlyDictionary<string, MetadadoDadoCongelado>?> resultado = ResolvedorMetadadosDadosCongelados.Resolver(processo, catalogo);

        resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
        resultado.Value!.Keys.Should().BeEquivalentTo(DadosCitadosNoProcesso.De(processo));
    }

    private static Dictionary<string, DadoCandidatoView> CatalogoDosCitados(ProcessoSeletivo processo)
    {
        DadoCandidatoView modelo = CatalogoDoConjuntoBasico.Dados[0];
        return DadosCitadosNoProcesso.De(processo).ToDictionary(static codigo => codigo,
            codigo => modelo with { Codigo = codigo, Binding = $"ATRIBUTO_CANDIDATO:{codigo}" }, StringComparer.Ordinal);
    }

    private static ProcessoSeletivo ProcessoComCota(bool citaOpcao)
    {
        ProcessoSeletivo processo = ProcessosDeTeste.SemConfiguracao("Processo", OrigemCandidatos.ImportacaoExterna);
        processo.DefinirDistribuicaoVagas([Oferta(citaOpcao)], DadosDeModalidadeDeTeste.DoCatalogo).IsSuccess.Should().BeTrue();
        return processo;
    }

    private static ConfiguracaoDistribuicaoVagas Oferta(bool citaOpcao) =>
        ConfiguracaoDistribuicaoVagas.Criar(new Guid("01a0d640-0000-7000-8000-000000000b01"),
            new DistribuicaoDeVagasDeclarada
            {
                VagasOfertadasBase = 20,
                PercentualDaReservaLegal = 1m,
                RegraDeDistribuicao = RegrasDoCatalogoDeTeste.DistribuicaoInstitucional.Referencia(),
                Modalidades = [Modalidade("AC", NaturezaLegalModalidade.Ampla, false), Modalidade("LI_EP", NaturezaLegalModalidade.CotaReservada, citaOpcao)],
            }, new DadosDaOfertaNoCadastro { OfertaCurso = OfertaCursoDeTeste.Medicina }).Value!;

    private static ModalidadeSelecionada Modalidade(string codigo, NaturezaLegalModalidade natureza, bool citaOpcao) =>
        ModalidadeSelecionada.Criar(ModalidadesNoCadastroDeTeste.Da(codigo, natureza, ComposicaoVagasModalidade.SuplementarAoTotal) with
        {
            RegraRemanejamento = natureza == NaturezaLegalModalidade.CotaReservada ? RegraRemanejamentoModalidade.SegueOrdemDeRemanejamento : null,
            RegraDeAplicabilidade = citaOpcao ? CondicaoOpcao() : PredicadoDnf.SemClausula,
            BaseLegal = "base legal",
        }, 10).Value!;

    private static PredicadoDnf CondicaoOpcao() => PredicadoDnf.CriarDeCondicoesAgrupadas([
        (0, CondicaoDnf.Criar(OpcaoPelasCotasDaLei.Dado, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!),
    ]).Value!;
}
