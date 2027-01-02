namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento;

using System.Text.Json.Nodes;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Results;
using Unifesspa.UniPlus.Selecao.Application.Services.DocumentoDaConfiguracao;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Errors;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Etapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Retificacao;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;

using Xunit;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.ColetaLidaDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.DocumentoLidoDeTeste;
using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.ProcessosSeletivos.LeituraDoDocumento.EtapasLidasDeTeste;

public sealed class InclusoesDaRetificacaoTests
{
    [Fact]
    public void Ler_EtapaMantidaSemFase_RecusaNoCampoDaFase()
    {
        EtapaProcesso etapa = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], Fase(0, "existente")).Etapas.Single();
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente().ComPartesIncluidas([], [etapa]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with { Etapas = [Etapa(3, "anterior")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        ParteRecusada recusa = lidas.Recusas.Should().ContainSingle().Which;
        recusa.Causa.Field.Should().Be("/etapas/3/faseChave");
        recusa.Causa.Error.Code.Should().Be("ProcessoSeletivo.EtapaSemFaseDeclarada");
        recusa.Causa.Error.Message.Should().Be(EtapasDoProcesso.EtapaSemFaseDeclarada(etapa.Nome).Message);
        lidas.FasesDasEtapasMantidas.Should().NotContainKey(etapa.Id);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ler_EtapasNovaEMantidaComFasesInexistentes_RecusaNaOrdemDaLeitura(bool mantidaPrimeiro)
    {
        EtapaProcesso etapa = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], Fase(0, "existente")).Etapas.Single();
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente().ComPartesIncluidas([], [etapa]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Etapas = mantidaPrimeiro ? [Etapa(0, "anterior", fase: "ausente"), Etapa(1, "nova", fase: "ausente")] : [Etapa(0, "nova", fase: "ausente"), Etapa(1, "anterior", fase: "ausente")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        lidas.Recusas.Select(r => (r.Causa.Field, r.Causa.Error.Code)).Should().Equal(
            ("/etapas/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente),
            ("/etapas/1/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Fact]
    public void Ler_EtapaMantidaComFaseInexistente_RecusaNoCampoDaFase()
    {
        EtapaProcesso etapa = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], Fase(0, "existente")).Etapas.Single();
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente().ComPartesIncluidas([], [etapa]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with { Etapas = [Etapa(3, "anterior", fase: "ausente")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        ParteRecusada recusa = lidas.Recusas.Should().ContainSingle().Which;
        recusa.Causa.Field.Should().Be("/etapas/3/faseChave");
        recusa.Causa.Error.Code.Should().Be(DocumentoDaConfiguracaoErrorCodes.ChaveInexistente);
        recusa.Causa.Error.Message.Should().Be("A chave citada não é de nenhuma fase do cronograma deste documento.");
        lidas.FasesDasEtapasMantidas.Should().NotContainKey(etapa.Id);
    }

    [Fact]
    public void Ler_FaseAntigaEmAndamentoEDestinoInexistente_RecusaSomenteAChave()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente();
        FaseCronograma fase = configuracao.Cronograma.CronogramaFases.Single();
        EtapaProcesso etapa = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], Fase(0, "existente")).Etapas.Single();
        configuracao = configuracao.ComPartesIncluidas([], [etapa]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with { Etapas = [Etapa(0, "anterior", fase: "ausente")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        AndamentoDasFases andamento = new([fase], [etapa], new() { Instante = LidoEm, FasesIniciadas = new([KeyValuePair.Create(fase.TipoFaseOrigemId, fase.UnidadeResponsavel?.OrigemId)]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() });
        AlteracoesDoDocumento alteracoes = new([new("/etapas", etapa.Chave.Valor, "faseChave", "/etapas/0/faseChave", TipoDaAlteracao.CampoAlterado)]);
        FieldError[] erros = [.. lidas.Recusas.Select(r => r.Causa), .. ConferenciaDaMudancaDeFaseDaEtapa.Conferir(alteracoes, andamento, [etapa])];
        erros.Select(e => (e.Field, e.Error.Code)).Should().Equal(("/etapas/0/faseChave", DocumentoDaConfiguracaoErrorCodes.ChaveInexistente));
    }

    [Theory]
    [InlineData("existente", "INSCRICAO")]
    [InlineData("nova", "RESULTADO")]
    [InlineData("ausente", null)]
    public void Ler_EtapaMantidaComFaseDeclarada_RegistraCodigoResolvido(string fase, string? codigo)
    {
        EtapaProcesso etapa = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], Fase(0, "existente")).Etapas.Single();
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente().ComPartesIncluidas([], [etapa]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente"), Fase(1, "nova", "RESULTADO")) with
        { Etapas = [Etapa(0, "anterior", fase: fase)] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        Dictionary<Guid, string> esperado = codigo is null || codigo == etapa.FaseCodigo ? [] : new() { [etapa.Id] = codigo };
        lidas.FasesDasEtapasMantidas.Should().BeEquivalentTo(esperado);
    }

    [Fact]
    public void Ler_EtapaMantidaEmOutraFaseExistente_RegistraNovoCodigo()
    {
        FaseNoDocumento[] fases = [Fase(0, "existente"), Fase(1, "outra", "RESULTADO")];
        ConfiguracaoDeclarada configuracao = Configuracao(DocumentoLidoDeTeste.Ler(Documento(fases)));
        EtapaProcesso etapa = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], fases).Etapas.Single();
        configuracao = configuracao.ComPartesIncluidas([], [etapa]);
        DeclaracoesDoDocumento documento = Documento(fases) with { Etapas = [Etapa(0, "anterior", fase: "outra")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        lidas.FasesDasEtapasMantidas.Should().BeEquivalentTo(new Dictionary<Guid, string> { [etapa.Id] = "RESULTADO" });
    }
    [Fact]
    public void Ler_SemPartesNovas_NaoIncluiPartes()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "existente")));
        lidas.Fases.Should().BeEmpty();
        lidas.Etapas.Should().BeEmpty();
        lidas.Recusas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_FaseNovaAoFim_AcrescentaComOrdemSeguinte()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "existente"), Fase(1, "nova", "RESULTADO")));
        lidas.Fases.Should().ContainSingle().Which.Ordem.Should().Be(2);
        lidas.OrdensDasFasesMantidas.Should().BeEmpty();
        lidas.Origem.PosicaoDeOrigem("fases", 1).Should().Be(1);
    }

    [Theory]
    [InlineData("a,b,c,d", "a,n,c,d", "a:1,n:2,c:3,d:4", "")]
    [InlineData("a,b", "a,n,b", "a:1,n:2,b:3", "b:3")]
    [InlineData("a,b", "n,a,b", "n:1,a:2,b:3", "a:2,b:3")]
    [InlineData("a,b", "a,n,m,b", "a:1,n:2,m:3,b:4", "b:4")]
    [InlineData("a,b", "b,n,a", "b:2,n:3,a:1", "")]
    public void Ler_FasesNoDocumento_CalculaOrdensDasNovasEDasMantidas(string baseTexto, string documentoTexto, string esperado, string alteradas)
    {
        ArgumentNullException.ThrowIfNull(baseTexto);
        ArgumentNullException.ThrowIfNull(documentoTexto);
        ArgumentNullException.ThrowIfNull(esperado);
        ArgumentNullException.ThrowIfNull(alteradas);
        FaseNoDocumento[] baseFases = Declarar(baseTexto);
        ConfiguracaoDeclarada configuracao = Configuracao(DocumentoLidoDeTeste.Ler(Documento(baseFases)));
        FaseCronograma[] existentes = [.. configuracao.Cronograma.CronogramaFases];
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(Declarar(documentoTexto)), CadastrosCompletos(), configuracao);
        Dictionary<string, int> ordens = existentes.Concat(lidas.Fases).Where(f => documentoTexto.Split(',').Contains(f.Chave.Valor, StringComparer.Ordinal))
            .ToDictionary(f => f.Chave.Valor, f => lidas.OrdensDasFasesMantidas.GetValueOrDefault(f.Id, f.Ordem), StringComparer.Ordinal);
        ordens.Should().BeEquivalentTo(Interpretar(esperado));
        lidas.OrdensDasFasesMantidas.Should().BeEquivalentTo(Interpretar(alteradas).ToDictionary(p => existentes.Single(f => f.Chave.Valor == p.Key).Id, p => p.Value));
    }

    private static FaseNoDocumento[] Declarar(string texto) =>
        [.. texto.Split(',').Select((chave, posicao) => Fase(posicao, chave, posicao == 0 ? "INSCRICAO" : "RESULTADO"))];

    private static Dictionary<string, int> Interpretar(string texto) => texto.Length == 0 ? new(StringComparer.Ordinal) :
        texto.Split(',').Select(par => par.Split(':')).ToDictionary(par => par[0], par => int.Parse(par[1], System.Globalization.CultureInfo.InvariantCulture), StringComparer.Ordinal);

    [Fact]
    public void Ler_FaseNovaComAssinantes_LevaListaAInclusao()
    {
        FaseNoDocumento nova = Fase(1, "nova", "RESULTADO") with { Assinantes = ["conta-b", "conta-a", "conta-b"] };
        InclusoesLidas lidas = Ler(Documento(Fase(0, "existente"), nova));
        lidas.Fases.Single().Assinantes!.Codigos.Should().Equal("conta-b", "conta-a", "conta-b");
    }

    [Fact]
    public void Ler_FaseNovaNoMeio_OcupaAPosicaoDoDocumento()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente();
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(Fase(0, "nova", "RESULTADO"), Fase(1, "existente")), CadastrosCompletos(), configuracao);
        lidas.Fases.Should().ContainSingle().Which.Ordem.Should().Be(1);
        lidas.OrdensDasFasesMantidas.Should().ContainSingle().Which.Should().Be(new KeyValuePair<Guid, int>(configuracao.Cronograma.CronogramaFases.Single().Id, 2));
        lidas.Origem.PosicaoDeOrigem("fases", 1).Should().Be(1);
        lidas.Origem.PosicaoDeOrigem("fases", 0).Should().Be(0);
    }

    [Theory]
    [InlineData("nova", "RESULTADO")]
    [InlineData("existente", "INSCRICAO")]
    public void Ler_EtapaCitaFaseDoResultado_ResolveAFase(string chave, string codigo)
    {
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente"), Fase(1, "nova", "RESULTADO")) with
        { Etapas = [Etapa(0, "etapa", fase: chave)] };
        InclusoesLidas lidas = Ler(documento);
        lidas.Etapas.Should().ContainSingle().Which.FaseCodigo.Should().Be(codigo);
        lidas.Recusas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_EtapaCitaFaseInexistente_RecusaNoPonteiroEnviado()
    {
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Etapas = [Etapa(3, "etapa", fase: "ausente")] };
        InclusoesLidas lidas = Ler(documento);
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/etapas/3/faseChave");
    }

    [Fact]
    public void Ler_TipoDeFaseAusente_RecusaNaPosicaoEnviada()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "existente"), Fase(4, "nova", "AUSENTE")));
        lidas.Fases.Should().BeEmpty();
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/cronograma/fases/4/tipoFaseCodigo");
    }

    [Fact]
    public void Ler_ParteNovaComUnidadeInexistente_UsaPosicoesCanonicaEEnviada()
    {
        InclusoesLidas lidas = Ler(Documento(Fase(0, "nova", "RESULTADO", "AUSENTE"), Fase(1, "existente")));
        lidas.Recusas.Should().ContainSingle().Which.Caminho.Should().Be("fases[0].unidadeResponsavel");
        lidas.Recusas.Single().Causa.Field.Should().Be("/cronograma/fases/0/unidadeResponsavelCodigo");
    }

    [Fact]
    public void Ler_EtapaNovaAntesDaExistente_ReordenaEPreservaPonteiro()
    {
        EtapaProcesso existente = EtapasLidasDeTeste.Ler([Etapa(0, "anterior", fase: "existente")], Fase(0, "existente")).Etapas.Single();
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente().ComPartesIncluidas([], [existente]);
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Etapas = [Etapa(0, "nova", fase: "ausente"), Etapa(1, "anterior", fase: "existente")] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        lidas.Etapas.Single().Ordem.Should().Be(2);
        lidas.Recusas.Single().Caminho.Should().Be("etapas[1].faseCodigo");
        lidas.Recusas.Single().Causa.Field.Should().Be("/etapas/0/faseChave");
        lidas.Origem.PosicaoDeOrigem("etapas", 1).Should().Be(0);
    }

    [Fact]
    public void Ler_IdentificadorDeOutroProcesso_IgnoraIdentificador()
    {
        Guid idDeOutroProcesso = ConfiguracaoExistente().Cronograma.CronogramaFases.Single().Id;
        JsonObject documento = new()
        {
            ["cronograma"] = new JsonObject
            {
                ["fases"] = new JsonArray(
            new JsonObject { ["id"] = idDeOutroProcesso.ToString(), ["chave"] = "nova", ["tipoFaseCodigo"] = "RESULTADO" })
            }
        };
        InclusoesLidas lidas = Ler(DeclaracoesDoDocumentoLidas.De(documento));
        lidas.Fases.Should().ContainSingle().Which.Id.Should().NotBe(idDeOutroProcesso);
        lidas.Fases.Single().Chave.Valor.Should().Be("nova");
    }

    [Fact]
    public void Ler_ReferenciaTemporalEmFaseNova_ResolveFaseExistente()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente();
        FaseNoDocumento nova = Fase(0, "nova", "RESULTADO") with { ReferenciaTemporalDosDados = new("FIM_FASE", null, "existente") };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(nova, Fase(1, "existente")), CadastrosCompletos(), configuracao);
        lidas.Fases.Single().ReferenciaTemporalDosDados!.FaseId.Should().Be(configuracao.Cronograma.CronogramaFases.Single().Id);
    }

    [Fact]
    public void ComPartesIncluidas_PartesLidas_FicamAoFimSemAlterarOriginal()
    {
        ConfiguracaoDeclarada anterior = ConfiguracaoExistente();
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(Fase(0, "nova", "RESULTADO")), CadastrosCompletos(), anterior);
        ConfiguracaoDeclarada seguinte = anterior.ComPartesIncluidas(lidas.Fases, lidas.Etapas);
        anterior.Cronograma.CronogramaFases.Should().ContainSingle();
        seguinte.Cronograma.CronogramaFases.Select(f => f.Chave.Valor).Should().Equal("existente", "nova");
    }

    [Fact]
    public void Ler_FaseNovaAntesDaExistente_ConverteRecusaDoPrazo()
    {
        ConfiguracaoDeclarada basePublicada = ConfiguracaoExistente();
        FaseNoDocumento nova = Fase(0, "nova", "RESULTADO") with { Janela = new(LidoEm, LidoEm.AddDays(2)) };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(Documento(nova, Fase(1, "existente")), CadastrosCompletos(), basePublicada);
        AndamentoDasFases andamento = new(
            basePublicada.Cronograma.CronogramaFases, [], new() { Instante = LidoEm, FasesIniciadas = new([]), ItensPublicados = new HashSet<IdentidadeDoItemDoEdital>() });
        foreach (FaseCronograma fase in basePublicada.Cronograma.CronogramaFases.Where(fase => lidas.OrdensDasFasesMantidas.ContainsKey(fase.Id)))
            fase.RetificarOrdem(lidas.OrdensDasFasesMantidas[fase.Id]);
        IReadOnlyList<FieldError> erros = ConferenciaDosPrazosDaRetificacao.Conferir(
            [.. basePublicada.Cronograma.CronogramaFases, .. lidas.Fases], [], andamento);
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.FasesEEtapas.PonteiroNoDocumento.Converter(erros, lidas.Origem)
            .Select(e => (e.Field, e.Error.Code)).Should().ContainSingle().Which.Should().Be(
                ("/cronograma/fases/0/inicio", "Retificacao.FaseNovaJaIniciada"));
    }

    [Theory]
    [InlineData("existente")]
    [InlineData("nova")]
    public void Ler_FormularioNovoEmFaseExistenteOuNova_ResolveIdentificador(string fase)
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente();
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente"), Fase(1, "nova", "RESULTADO")) with
        { Formularios = [DoFormulario(2, "NOVO", fase)] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), configuracao);
        Guid id = fase == "nova" ? lidas.Fases.Single().Id : configuracao.Cronograma.CronogramaFases.Single().Id;
        lidas.FormulariosNovos!.Coleta.Formularios.Single().FaseId.Should().Be(id);
        lidas.Recusas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_FormularioEmFaseRecusada_NaoAcrescentaCausa()
    {
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente"), Fase(1, "nova", "AUSENTE")) with
        { Formularios = [DoFormulario(2, "NOVO", "nova")] };
        InclusoesLidas lidas = Ler(documento);
        lidas.FormulariosNovos!.Coleta.Formularios.Should().BeEmpty();
        lidas.Recusas.Should().ContainSingle().Which.Causa.Field.Should().Be("/cronograma/fases/1/tipoFaseCodigo");
        lidas.FormulariosNovos.Origem.FormularioPodeTerFicadoDeFora("NOVO").Should().BeTrue();
    }

    [Fact]
    public void Ler_ItensAusentesDoCadastro_AcumulaRecusasNasPosicoesDoDocumento()
    {
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Formularios = [DoFormulario(4, "NOVO", "existente").ComItens(Item(2, "AUSENTE_A", 1), Item(5, "AUSENTE_B", 2))] };
        InclusoesLidas lidas = Ler(documento);
        lidas.Recusas.Select(p => p.Causa.Field).Should().Contain(["/formularios/4/itens/2/codigoDoDado", "/formularios/4/itens/5/codigoDoDado"]);
        new[] { "AUSENTE_A", "AUSENTE_B" }.Should().OnlyContain(dado => lidas.FormulariosNovos!.Origem.DadoEnviadoSemAdocao(dado));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Ler_DadoDeFormularioExistente_RecusaSomenteQuandoMantido(bool mantido)
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoComFormulario();
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento.FormularioNoDocumento novo = DoFormulario(2, "NOVO", "existente").ComItens(Item(3, Renda, 1));
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Formularios = mantido ? [DoFormulario(0, "ANTERIOR", "existente"), novo] : [novo] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosComColeta(), configuracao);
        if (mantido)
            lidas.Recusas.Should().ContainSingle().Which.Causa.Error.Code.Should().Be(DadoColetadoErrorCodes.DadoDuplicado);
        else
            lidas.Recusas.Should().BeEmpty();
    }

    [Fact]
    public void Ler_FormularioMantidoComReferenciasAusentes_NaoLeSeuConteudo()
    {
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        {
            Formularios = [DoFormulario(0, "ANTERIOR", "existente")
                .ComItens(Item(0, "DADO_AUSENTE", 1)).ComTermos(TermoExigido(0, "ACEITE", "TERMO_AUSENTE", 1))],
        };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), ConfiguracaoComFormulario());
        lidas.Recusas.Should().BeEmpty();
        lidas.FormulariosNovos!.Coleta.Formularios.Should().BeEmpty();
    }

    [Theory]
    [InlineData("FAMILIARES", true)]
    [InlineData(RendaDoMembro, true)]
    [InlineData("FAMILIARES", false)]
    [InlineData(RendaDoMembro, false)]
    public void Ler_CodigoDeGrupoOuCampoDoFormularioAnterior_RecusaSomenteQuandoMantido(string codigo, bool mantido)
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoComGrupo();
        Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.LeituraDoDocumento.FormularioNoDocumento novo = DoFormulario(2, "NOVO", "existente").ComGrupos(Grupo(3, codigo, 1, Item(0, BaixaRenda, 1)));
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Formularios = mantido ? [DoFormulario(0, "ANTERIOR", "existente"), novo] : [novo] };

        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(documento, CadastrosComColeta(), configuracao);
        if (mantido)
            lidas.Recusas.Should().ContainSingle().Which.Causa.Error.Code.Should().Be(DadoColetadoErrorCodes.DadoDuplicado);
        else
            lidas.Recusas.Should().BeEmpty();
    }

    private static ConfiguracaoDeclarada ConfiguracaoComGrupo()
    {
        ConfiguracaoDeclarada raiz = ConfiguracaoExistente();
        DeclaracoesDoDocumento anterior = Documento(Fase(0, "existente")) with
        { Formularios = [DoFormulario(0, "ANTERIOR", "existente").ComGrupos(Grupo(0, "FAMILIARES", 1, Item(0, RendaDoMembro, 1)))] };
        InclusoesLidas lidas = InclusoesDaRetificacao.Ler(anterior, CadastrosComColeta(), raiz);
        lidas.Recusas.Should().BeEmpty();
        ColetaDeclarada coleta = lidas.FormulariosNovos!.Coleta;
        return new(raiz.Identidade, raiz.Cronograma, raiz.Avaliacao, raiz.Vagas, raiz.Exigencias, coleta, raiz.DivulgacaoETaxa);
    }

    private static ConfiguracaoDeclarada ConfiguracaoComFormulario()
    {
        ConfiguracaoDeclarada configuracao = ConfiguracaoExistente();
        DeclaracoesDoDocumento documento = Documento(Fase(0, "existente")) with
        { Formularios = [DoFormulario(0, "ANTERIOR", "existente").ComItens(Item(0, Renda, 1))] };
        ColetaDeclarada coleta = InclusoesDaRetificacao.Ler(documento, CadastrosComColeta(), configuracao).FormulariosNovos!.Coleta;
        return new(configuracao.Identidade, configuracao.Cronograma, configuracao.Avaliacao, configuracao.Vagas, configuracao.Exigencias, coleta, configuracao.DivulgacaoETaxa);
    }

    private static CadastrosCitadosNoDocumento CadastrosComColeta()
    {
        CadastrosCitadosNoDocumento completos = CadastrosCompletos();
        return new(LidoEm) { TiposFase = completos.TiposFase, Unidades = completos.Unidades, TiposDeEtapa = completos.TiposDeEtapa, Catalogo = CadastrosDaColeta().Catalogo };
    }

    private static InclusoesLidas Ler(DeclaracoesDoDocumento documento) =>
        InclusoesDaRetificacao.Ler(documento, CadastrosCompletos(), ConfiguracaoExistente());

    private static ConfiguracaoDeclarada ConfiguracaoExistente()
    {
        ConfiguracaoDeclarada raiz = Configuracao(DocumentoLidoDeTeste.Ler(Documento(Fase(0, "existente"))));
        return new(raiz.Identidade, raiz.Cronograma, new AvaliacaoDeclarada([], [], null), raiz.Vagas, raiz.Exigencias, raiz.Coleta, raiz.DivulgacaoETaxa);
    }

    private static CadastrosCitadosNoDocumento CadastrosCompletos()
    {
        CadastrosCitadosNoDocumento fases = Cadastros();
        CadastrosCitadosNoDocumento etapas = CadastrosDasEtapas();
        return new(LidoEm) { TiposFase = fases.TiposFase, Unidades = fases.Unidades, TiposDeEtapa = etapas.TiposDeEtapa, Catalogo = etapas.Catalogo };
    }
}
