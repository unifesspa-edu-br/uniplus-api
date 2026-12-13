namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Commands;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Application.Abstractions.Authentication;
using Unifesspa.UniPlus.Application.Abstractions.Interfaces;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.Commands.Inscricoes;
using Unifesspa.UniPlus.Selecao.Application.DTOs;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.Interfaces;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Dados;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static FormularioDoEnvioDeTeste;
using static SubmeterDeTeste;

/// <summary>
/// A consulta feita depois do envio usa a residência gravada, sem voltar ao geo.
/// </summary>
public sealed class SubmeterInscricaoConsultaDepoisDoEnvioTests
{
    [Fact(DisplayName = "Regra sobre o município do grupo mantém o veredito depois do envio")]
    public async Task Consulta_RegraSobreMunicipioDeGrupo_TemOMesmoVeredito()
    {
        Cenario cenario = new(MontarVersaoComItemObrigatorioETermo(grupos: [Locais()]));
        InscricaoRequest pedido = cenario.Pedido with
        {
            Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>>(StringComparer.Ordinal)
            {
                ["LOCAIS"] = [new("local-1", Texto(("LOCAL_MUNICIPIO", Belem), ("OBSERVACAO_DE_BELEM", "Perto do centro")))],
            },
        };
        await cenario.EnviarAsync(pedido);
        cenario.Inscricao.Formulario.Preenchimento.Grupos["LOCAIS"].Single().Respostas.Should().ContainKey("OBSERVACAO_DE_BELEM");
        ResultadoDaAvaliacaoDaInscricao consulta = await cenario.ConsultarAsync();
        consulta.Formulario.Grupos.Single().Ocorrencias.Single().Itens.Single(static i => i.DadoCodigo == "OBSERVACAO_DE_BELEM")
            .Visivel.Should().Be(Ternario.Verdadeiro);
    }

    [Fact(DisplayName = "Consulta após o envio mantém a residência gravada mesmo com o Geo indisponível")]
    public async Task Consulta_DepoisDoEnvio_UsaAResidenciaGravadaSemOGeo()
    {
        Cenario cenario = new(MontarVersaoComItemObrigatorioETermo(exigencias: ExigenciaRegional));
        await cenario.EnviarAsync(cenario.Pedido);
        ResultadoDaAvaliacaoDaInscricao consulta = await cenario.ConsultarAsync();
        cenario.Inscricao.Formulario.Derivados["MUNICIPIO_RESIDENCIA"].GetRawText().Should().Be(ValorDeMunicipio.Gravado(Belem, "Belém").GetRawText());
        consulta.Documentos.Itens.Single().Situacao.Should().Be(SituacaoDoDocumento.Pendente);
    }

    [Fact(DisplayName = "Consulta com outra data de nascimento recalcula a idade e mantém a residência do envio")]
    public async Task Consulta_DataDeNascimentoMudada_RecalculaAFaixaEtariaESegueComAResidenciaGravada()
    {
        Cenario cenario = new(MontarVersaoComItemObrigatorioETermo(exigencias: ExigenciasDeIdadeEResidencia));
        await cenario.EnviarAsync(cenario.Pedido);
        ResultadoDaAvaliacaoDaInscricao consulta = await cenario.ConsultarAsync(Texto(("DATA_NASCIMENTO", "2010-01-01")));
        Dictionary<string, SituacaoDoDocumento> situacoes = consulta.Documentos.Itens.ToDictionary(static d => d.Documento.TipoDocumentoCodigo, static d => d.Situacao);
        situacoes["AOS16"].Should().Be(SituacaoDoDocumento.Pendente, "a faixa etária vem da data de nascimento do corpo");
        situacoes["AOS26"].Should().NotBe(SituacaoDoDocumento.Pendente);
        situacoes["DEBELEM"].Should().Be(SituacaoDoDocumento.Pendente, "a residência vem da gravada no envio");
    }

    [Fact]
    public async Task Enviar_FamiliaComAdultaEMenor_GravaSomenteAMaioridadeCitadaEmCadaPessoa()
    {
        DateOnly referencia = new(2027, 1, 29);
        Cenario cenario = new(MontarVersaoComItemObrigatorioETermo(grupos: [Familia()], referencias: [new(IdadeDoMembro.Maioridade, referencia, null)]));
        OcorrenciaDeGrupoInscricaoInput[] pessoas = FamiliaRespondida();
        await cenario.EnviarAsync(cenario.Pedido with { Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> { ["FAMILIA"] = pessoas } });
        IReadOnlyList<OcorrenciaDeGrupoInscricao> gravadas = cenario.Inscricao.Formulario.Preenchimento.Grupos["FAMILIA"];
        gravadas.Select(static o => o.Calculadas.Single().Value.Resposta.GetBoolean()).Should().Equal(true, false);
        gravadas.Should().OnlyContain(o => o.Calculadas[IdadeDoMembro.Maioridade].Referencia == referencia);
        ResultadoDaAvaliacaoDaInscricao consulta = await cenario.ConsultarAsync();
        IReadOnlyList<AvaliacaoOcorrencia> membros = consulta.Formulario.Grupos.Single().Ocorrencias;
        membros.Select(static o => o.Itens.Single(i => i.DadoCodigo == "CPF_MEMBRO_FAMILIA").Obrigatorio).Should().Equal(Ternario.Verdadeiro, Ternario.Falso);
        membros.Select(static o => o.Itens.Single(i => i.DadoCodigo == "SOB_GUARDA_MEMBRO_FAMILIA").Visivel).Should().Equal(Ternario.Falso, Ternario.Verdadeiro);
        membros.Select(static o => o.Itens.Single(i => i.DadoCodigo == "DECLARA_IRPF_MEMBRO_FAMILIA").Visivel).Should().Equal(Ternario.Verdadeiro, Ternario.Falso);
    }

    [Fact]
    public async Task AvaliarFormulario_CorrecaoComReferenciaAlterada_PreservaNascimentoMantidoERecalculaAlterado()
    {
        DateOnly referencia = new(2027, 1, 29);
        Cenario cenario = new(MontarVersaoComItemObrigatorioETermo(grupos: [Familia()], referencias: [new(IdadeDoMembro.Maioridade, referencia, null)]));
        OcorrenciaDeGrupoInscricaoInput[] pessoas = FamiliaRespondida();
        await cenario.EnviarAsync(cenario.Pedido with { Grupos = new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> { ["FAMILIA"] = pessoas } });
        pessoas[1] = pessoas[1] with { Respostas = Texto((IdadeDoMembro.Nascimento, "2000-01-30")) };
        ResultadoDaAvaliacaoDaInscricao avaliacao = await cenario.AvaliarCorrecaoAsync(pessoas);
        avaliacao.Formulario.Grupos.Single().Ocorrencias.Select(static o => o.Itens.Single(i => i.DadoCodigo == "DECLARA_IRPF_MEMBRO_FAMILIA").Visivel)
            .Should().Equal(Ternario.Verdadeiro, Ternario.Verdadeiro);
    }

    [Theory]
    [InlineData("2010-01-01", 17, false)]
    [InlineData("2000-01-01", 42, false)]
    public async Task AvaliarFormulario_CorrecaoNaRaiz_ComparaComNascimentoDoEnvio(string nascimento, int idade, bool maior)
    {
        Cenario cenario = await CenarioComMembroEnviadoAsync();
        PedidoDoRascunho pedido = await cenario.PedidoComCorrecaoAsync(nascimento);
        AvaliacaoOcorrencia pessoa = ConferenciaDoPedidoDoRascunho.AvaliarFormulario(pedido).Value!.Formulario.Grupos.Single().Ocorrencias.Single(static p => p.Id == "candidato");
        pessoa.Calculadas[IdadeDoMembro.Idade].Resposta.GetInt32().Should().Be(idade);
        pessoa.Calculadas[IdadeDoMembro.Maioridade].Resposta.GetBoolean().Should().Be(maior);
    }

    [Theory]
    [InlineData("2010-01-01", 17, false)]
    [InlineData("2000-01-01", 42, false)]
    public async Task AvaliarFormulario_CorrecaoDeMembro_ComparaComNascimentoDoEnvio(string nascimento, int idade, bool maior)
    {
        Cenario cenario = await CenarioComMembroEnviadoAsync();
        PedidoDoRascunho pedido = await cenario.PedidoComCorrecaoAsync("2000-01-01", nascimento);
        pedido.Correcoes!.Todas.Should().NotBeEmpty();
        AvaliacaoOcorrencia membro = ConferenciaDoPedidoDoRascunho.AvaliarFormulario(pedido).Value!.Formulario.Grupos.Single().Ocorrencias.Single(static p => p.Id == "membro");
        membro.Calculadas[IdadeDoMembro.Idade].Resposta.GetInt32().Should().Be(idade);
        membro.Calculadas[IdadeDoMembro.Maioridade].Resposta.GetBoolean().Should().Be(maior);
        membro.Calculadas.Values.Should().OnlyContain(c => c.Referencia == new DateOnly(2027, 1, 29));
    }

    internal static async Task<Cenario> CenarioComMembroEnviadoAsync(
        Func<ProcessoSeletivo, (IReadOnlyList<DocumentoExigido>, IReadOnlyList<RegraDeComprovacao>)>? exigencias = null,
        DatasDeReferenciaDosDados.DataDoDado[]? referencias = null)
    {
        Cenario cenario = new(MontarVersaoComItemObrigatorioETermo(grupos: [FamiliaComCandidato()], referencias: referencias ?? ReferenciasDaFamilia(), exigencias: exigencias));
        await cenario.EnviarAsync(cenario.Pedido with { Grupos = FamiliaComMembroRespondida() });
        OcorrenciaDeGrupoInscricao gravado = cenario.Inscricao.Formulario.Preenchimento.Grupos["FAMILIA"].Single(static p => p.Id == "membro");
        gravado.Respostas[IdadeDoMembro.Nascimento].GetString().Should().Be("2000-01-01");
        gravado.Calculadas[IdadeDoMembro.Idade].Resposta.GetInt32().Should().Be(referencias is null ? 27 : 25);
        gravado.Calculadas[IdadeDoMembro.Maioridade].Resposta.GetBoolean().Should().BeTrue();
        gravado.Calculadas.Values.Should().OnlyContain(c => c.Referencia == (referencias == null ? new DateOnly(2027, 1, 29) : new DateOnly(2025, 1, 29)));
        cenario.GravarCalculosDistintos();
        return cenario;
    }

    private static DatasDeReferenciaDosDados.DataDoDado[] ReferenciasDaFamilia() =>
        [new(IdadeDoMembro.Idade, new DateOnly(2027, 1, 29), null), new(IdadeDoMembro.Maioridade, new DateOnly(2027, 1, 29), null)];

    private static GrupoColetado FamiliaComCandidato() => GrupoColetadoDeTeste.Agrupando("FAMILIA", 1).ComOcorrencias(1, 5).IncluindoOCandidato().ComCampos(
        DadoColetadoDeTeste.Coletando(CandidatoComoMembro.DadoParentesco, 0).DeTexto("LIVRE").ComObrigatoriedade(Obrigatoriedade.Sempre).Construir(),
        DadoColetadoDeTeste.Coletando(IdadeDoMembro.Nascimento, 1).DoTipo(TipoDeCampo.Data).Construir(),
        DadoColetadoDeTeste.Coletando("IDADE_EXIBIDA", 2).DeTexto("LIVRE").ExibidoQuando(ExibicaoDeTeste.Quando(IdadeDoMembro.Idade, Operador.Igual, 27)).Construir(),
        DadoColetadoDeTeste.Coletando("MAIOR_EXIBIDO", 3).DeTexto("LIVRE").ExibidoQuando(ExibicaoDeTeste.Quando(IdadeDoMembro.Maioridade, Operador.Igual, true)).Construir()).Construir();

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> FamiliaComCandidatoRespondida() => new()
    {
        ["FAMILIA"] = [new("candidato", Texto((CandidatoComoMembro.DadoParentesco, CandidatoComoMembro.ProprioCandidato)))],
    };

    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> FamiliaComMembroRespondida()
    {
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> familia = FamiliaComCandidatoRespondida();
        familia["FAMILIA"] = [.. familia["FAMILIA"], new("membro", Texto((CandidatoComoMembro.DadoParentesco, "IRMAO"), (IdadeDoMembro.Nascimento, "2000-01-01")))];
        return familia;
    }

    private static OcorrenciaDeGrupoInscricaoInput[] FamiliaRespondida()
    {
        Dictionary<string, JsonElement> adulta = Texto((IdadeDoMembro.Nascimento, "2009-01-28"), ("CPF_MEMBRO_FAMILIA", PersonasDeTeste.KevinCarvalho.Valor));
        Dictionary<string, JsonElement> menor = Texto((IdadeDoMembro.Nascimento, "2009-01-30"));
        adulta["DECLARA_IRPF_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement(true);
        menor["SOB_GUARDA_MEMBRO_FAMILIA"] = JsonSerializer.SerializeToElement(false);
        return [new("adulta", adulta), new("menor", menor)];
    }

    private static GrupoColetado Familia() => GrupoColetadoDeTeste.Agrupando("FAMILIA", 1).ComOcorrencias(1, 5).ComCampos(
        DadoColetadoDeTeste.Coletando(IdadeDoMembro.Nascimento, 0).DoTipo(TipoDeCampo.Data).Construir(),
        DadoColetadoDeTeste.Coletando("CPF_MEMBRO_FAMILIA", 1).DeTexto("CPF")
            .ComObrigatoriedade(Obrigatoriedade.Quando(ExibicaoDeTeste.Quando(IdadeDoMembro.Maioridade, Operador.Igual, true))).Construir(),
        DadoColetadoDeTeste.Coletando("SOB_GUARDA_MEMBRO_FAMILIA", 2).DoTipo(TipoDeCampo.SimOuNao)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ExibidoQuando(ExibicaoDeTeste.Quando(IdadeDoMembro.Maioridade, Operador.Igual, false)).Construir(),
        DadoColetadoDeTeste.Coletando("DECLARA_IRPF_MEMBRO_FAMILIA", 3).DoTipo(TipoDeCampo.SimOuNao)
            .ComObrigatoriedade(Obrigatoriedade.Sempre).ExibidoQuando(ExibicaoDeTeste.Quando(IdadeDoMembro.Maioridade, Operador.Igual, true)).Construir()).Construir();

    private static GrupoColetado Locais()
    {
        DadoColetado observacao = DadoColetadoDeTeste.Coletando("OBSERVACAO_DE_BELEM", 1)
            .ComRotulo("Observação")
            .DeTexto("LIVRE")
            .ExibidoQuando(ExibicaoDeTeste.Quando("LOCAL_MUNICIPIO", Operador.Igual, Belem))
            .Construir();
        return GrupoColetadoDeTeste.Agrupando("LOCAIS", 1)
            .ComRotulo("Locais")
            .ComOcorrencias(0, null)
            .ComCampos(GrupoMunicipal().Subitens[0], observacao)
            .Construir();
    }

    internal static DocumentoExigido DocumentoCondicional(Guid fase, string codigo, string dado, JsonElement valor) =>
        DocumentoExigidoDeTeste.Novo()
            .NaFase(fase)
            .ComTipo(codigo, codigo, "CAT")
            .Condicional([CondicaoGatilho.Criar(0, dado, Operador.Igual, valor).Value!])
            .Facultativa()
            .NoFormulario(PapelDoFormularioDeTeste.Inscricao)
            .Criar().Value!;

    private static (IReadOnlyList<DocumentoExigido>, IReadOnlyList<RegraDeComprovacao>) ExigenciaRegional(ProcessoSeletivo processo)
    {
        DocumentoExigido regional = DocumentoCondicional(processo.CronogramaFases.First(static f => f.ColetaInscricao).Id,
            "REGIONAL", "MUNICIPIO_RESIDENCIA", JsonSerializer.SerializeToElement(Belem));
        return ([regional], [RegraDeComprovacao.CriarRegraDeDocumento(regional, 0).Value!]);
    }

    private static (IReadOnlyList<DocumentoExigido>, IReadOnlyList<RegraDeComprovacao>) ExigenciasDeIdadeEResidencia(ProcessoSeletivo processo)
    {
        Guid fase = processo.CronogramaFases.First(static f => f.ColetaInscricao).Id;
        DocumentoExigido aos26 = DocumentoCondicional(fase, "AOS26", "FAIXA_ETARIA", JsonSerializer.SerializeToElement(26));
        DocumentoExigido aos16 = DocumentoCondicional(fase, "AOS16", "FAIXA_ETARIA", JsonSerializer.SerializeToElement(16));
        DocumentoExigido deBelem = DocumentoCondicional(fase, "DEBELEM", "MUNICIPIO_RESIDENCIA", JsonSerializer.SerializeToElement(Belem));
        return ([aos26, aos16, deBelem], [RegraDeComprovacao.CriarRegraDeDocumento(aos26, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(aos16, 1).Value!, RegraDeComprovacao.CriarRegraDeDocumento(deBelem, 2).Value!]);
    }

    internal sealed class Cenario
    {
        private readonly IConsultasDaInscricaoDoDono _consultas = Substitute.For<IConsultasDaInscricaoDoDono>();
        private readonly IInscricaoRepository _inscricoes = Substitute.For<IInscricaoRepository>();
        private readonly IProcessoSeletivoRepository _processos = Substitute.For<IProcessoSeletivoRepository>();
        private readonly IRegistroCodecsEnvelope _codecs = Substitute.For<IRegistroCodecsEnvelope>();

        public Cenario((VersaoConfiguracao Versao, ConfiguracaoPublicada Configuracao, VersaoTermoEscolhida Termo) configuracao)
        {
            Cpf cpf = PersonasDeTeste.FernandaDrumond;
            Inscricao = NovaInscricao(cpf, "conta-1", configuracao.Versao.Id);
            Pedido = RequestComApelidoETermoAceito(cpf, configuracao.Termo, configuracao.Configuracao);
            _consultas.ConfigurarLeituraDoDono(Inscricao);
            DivulgacaoDeTeste.ConfigurarVersao(_processos, _codecs, configuracao.Versao, configuracao.Configuracao);
        }

        public Inscricao Inscricao { get; private set; }
        public InscricaoRequest Pedido { get; }
        public IProcessoSeletivoRepository Processos => _processos;
        public IRegistroCodecsEnvelope Codecs => _codecs;

        public void GravarCalculosDistintos(bool maior = false)
        {
            FormularioDaInscricao anterior = Inscricao.Formulario;
            OcorrenciaDeGrupoInscricao[] pessoas = anterior.Preenchimento.Grupos["FAMILIA"].Select(p => ComCalculosDistintos(p, maior)).ToArray();
            PreenchimentoDoCandidato preenchimento = anterior.Preenchimento.ComGrupos(
                new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(anterior.Preenchimento.Grupos) { ["FAMILIA"] = pessoas });
            FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(anterior.VersaoFormularioId, preenchimento,
                anterior.Derivados, anterior.DefinicoesDasRespostas, anterior.FormulariosDasRespostas);
            Inscricao = Inscricao.Reidratar(Inscricao.Id, Inscricao.ProcessoSeletivoId, Inscricao.Titular, Inscricao.Estado,
                formulario, Inscricao.Revisao, new DatasDeGravacaoDaInscricao(Inscricao.CreatedAt, Inscricao.UpdatedAt));
        }

        private static OcorrenciaDeGrupoInscricao ComCalculosDistintos(OcorrenciaDeGrupoInscricao pessoa, bool maior) => pessoa with
        {
            Calculadas = new Dictionary<string, RespostaCalculadaComData>
            {
                [IdadeDoMembro.Idade] = new(JsonSerializer.SerializeToElement(42), new DateOnly(2027, 1, 29)),
                [IdadeDoMembro.Maioridade] = new(JsonSerializer.SerializeToElement(maior), new DateOnly(2027, 1, 29)),
            },
        };

        public async Task EnviarAsync(InscricaoRequest pedido)
        {
            Result<ReciboDaInscricaoDto> enviada = await SubmeterAsync(
                new SubmeterInscricaoCommand(ProcessoId, pedido, PrecondicaoIfMatch.DeTags([Inscricao.ETag])),
                (_inscricoes, _consultas), _processos, _codecs, Substitute.For<IUnitOfWork>(), UsuarioComCpf(PersonasDeTeste.FernandaDrumond), GeoQueConhece());
            enviada.IsSuccess.Should().BeTrue(enviada.Error?.Message);
        }

        public async Task<ResultadoDaAvaliacaoDaInscricao> AvaliarCorrecaoAsync(OcorrenciaDeGrupoInscricaoInput[] pessoas)
        {
            Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(_processos, _codecs).ResolverAsync(
                Inscricao.Formulario.VersaoFormularioId, ProcessoId, Inscricao.Formulario.Preenchimento.Opcoes.Primeira,
                Inscricao.Formulario.Preenchimento.Opcoes.Segunda, CancellationToken.None);
            ContextoDaVersaoFixada alterado = contexto.Value! with { DatasDeReferenciaDosDados = [new(IdadeDoMembro.Maioridade, new DateOnly(2025, 1, 29), null)] };
            InscricaoRequest request = new(null, null, new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricaoInput>> { ["FAMILIA"] = pessoas }, null);
            PedidoDoRascunho pedido = new(Inscricao, alterado, new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc), CorpoDoRascunho.De(request).Value!)
            { Correcoes = new CorrecoesDaInscricao(Inscricao.Id, new Dictionary<string, Guid>(), []) };
            Result<ResultadoDaAvaliacaoDaInscricao> resultado = ConferenciaDoPedidoDoRascunho.AvaliarFormulario(pedido);
            resultado.IsSuccess.Should().BeTrue(resultado.Error?.Message);
            return resultado.Value!;
        }

        public async Task<PedidoDoRascunho> PedidoComCorrecaoAsync(string nascimento, string? nascimentoDoMembro = null)
        {
            Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(_processos, _codecs).ResolverAsync(
                Inscricao.Formulario.VersaoFormularioId, ProcessoId, Inscricao.Formulario.Preenchimento.Opcoes.Primeira,
                Inscricao.Formulario.Preenchimento.Opcoes.Segunda, CancellationToken.None);
            CorrecoesDaInscricao correcoes = PrepararCorrecoes(nascimento, nascimentoDoMembro);
            ContextoDaVersaoFixada alterado = contexto.Value! with { DatasDeReferenciaDosDados = [new(IdadeDoMembro.Idade, new DateOnly(2025, 1, 29), null), new(IdadeDoMembro.Maioridade, new DateOnly(2025, 1, 29), null)] };
            return new(Inscricao, alterado, new EnvioDasRespostas(DivulgacaoDeTeste.DentroDoPeriodo, TimeZoneInfo.Utc),
                CorpoDoRascunho.De(new InscricaoRequest(null, null, null, null)).Value!)
            { Correcoes = correcoes };
        }

        private CorrecoesDaInscricao PrepararCorrecoes(string nascimento, string? nascimentoDoMembro)
        {
            FormularioDaInscricao anterior = Inscricao.Formulario;
            PreenchimentoDoCandidato preenchimento = ComRespostasCorrigidas(anterior.Preenchimento, nascimento, nascimentoDoMembro);
            FormularioDaInscricao editado = FormularioDaInscricao.Reidratar(anterior.VersaoFormularioId, preenchimento,
                anterior.Derivados, anterior.DefinicoesDasRespostas, anterior.FormulariosDasRespostas);
            CorrecoesDaInscricao correcoes = new(Inscricao.Id, anterior.FormulariosDasRespostas.FasesDosFormularios.Keys
                .ToDictionary(static codigo => codigo, static _ => Guid.NewGuid(), StringComparer.Ordinal), []);
            correcoes.Distribuir(editado, anterior);
            return correcoes;
        }

        private static PreenchimentoDoCandidato ComRespostasCorrigidas(PreenchimentoDoCandidato original, string nascimento, string? nascimentoDoMembro)
        {
            Dictionary<string, JsonElement> respostas = new(original.Respostas) { ["DATA_NASCIMENTO"] = JsonSerializer.SerializeToElement(nascimento), ["APELIDO"] = JsonSerializer.SerializeToElement("Corrigido") };
            PreenchimentoDoCandidato preenchimento = original.ComRespostas(respostas);
            return nascimentoDoMembro is null ? preenchimento : ComNascimentoDoMembro(preenchimento, nascimentoDoMembro);
        }

        private static PreenchimentoDoCandidato ComNascimentoDoMembro(PreenchimentoDoCandidato preenchimento, string nascimento)
        {
            OcorrenciaDeGrupoInscricao[] pessoas = preenchimento.Grupos["FAMILIA"].Select(p => p.Id == "membro"
                ? p with { Respostas = new Dictionary<string, JsonElement>(p.Respostas) { [IdadeDoMembro.Nascimento] = JsonSerializer.SerializeToElement(nascimento) } }
                : p).ToArray();
            return preenchimento.ComGrupos(new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>(preenchimento.Grupos) { ["FAMILIA"] = pessoas });
        }

        public async Task<ResultadoDaAvaliacaoDaInscricao> ConsultarAsync(IReadOnlyDictionary<string, JsonElement>? respostas = null)
        {
            Result<ContextoDaVersaoFixada> contexto = await new ContextoDaVersaoFixadaResolver(_processos, _codecs).ResolverAsync(
                Inscricao.Formulario.VersaoFormularioId, ProcessoId, Inscricao.Formulario.Preenchimento.Opcoes.Primeira,
                Inscricao.Formulario.Preenchimento.Opcoes.Segunda, CancellationToken.None);
            ArquivosDaInscricao arquivos = await new DocumentosEnviadosDaInscricao(Substitute.For<IDocumentoDaInscricaoRepository>(), NSubstitute.Substitute.For<Unifesspa.UniPlus.Selecao.Domain.Interfaces.ICorrecaoPendenteRepository>(), new CenarioDosDocumentosDaInscricaoDeTeste().ResolverPermissao()).CarregarAsync(Inscricao.Id, CancellationToken.None);
            Result<ResultadoDaAvaliacaoDaInscricao> consulta = await new PreparacaoDaAvaliacaoDaInscricao(GeoQueConhece().Indisponivel()).AvaliarAsync(
                Inscricao, contexto.Value!, respostas ?? new Dictionary<string, JsonElement>(StringComparer.Ordinal),
                new Dictionary<string, IReadOnlyList<OcorrenciaRespondida>>(StringComparer.Ordinal),
                new EnvioDasRespostas(DivulgacaoDeTeste.Relogio.GetUtcNow(), TimeZoneInfo.Utc), arquivos, CancellationToken.None);
            consulta.IsSuccess.Should().BeTrue(consulta.Error?.Message);
            return consulta.Value!;
        }
    }
}
