namespace Unifesspa.UniPlus.Selecao.Infrastructure.UnitTests.Persistence;

using System.Text.Json;

using AwesomeAssertions;

using NSubstitute;

using Unifesspa.UniPlus.Infrastructure.Core.Cryptography;
using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Records;
using Unifesspa.UniPlus.Selecao.Infrastructure.Persistence.Repositories;
using Unifesspa.UniPlus.Testes.Compartilhado;

public sealed class PreenchimentosDaInscricaoTests
{
    private static readonly DateTimeOffset Agora = DateTimeOffset.UnixEpoch;
    private readonly TraducaoDaInscricao _traducao = new(new ValorGravadoDaResposta(Substitute.For<IUniPlusEncryptionService>(), new RespostasCifradasLidas()));

    [Fact]
    public void ParaGravar_DoisRascunhosNaMesmaFase_RetornaSomenteFormularioDaOperacao()
    {
        Guid inscricaoId = Guid.CreateVersion7();
        PreenchimentoDoFormularioRecord primeiro = new() { InscricaoId = inscricaoId, FormularioCodigo = "PRIMEIRO", FaseChave = "FASE", Motivo = MotivoDoPreenchimento.Formulario, Situacao = SituacaoDoPreenchimento.Rascunho };
        PreenchimentoDoFormularioRecord segundo = new() { InscricaoId = inscricaoId, FormularioCodigo = "SEGUNDO", FaseChave = "FASE", Motivo = MotivoDoPreenchimento.Formulario, Situacao = SituacaoDoPreenchimento.Rascunho };
        IQueryable<PreenchimentoDoFormularioRecord> existentes = new[] { primeiro, segundo }.AsQueryable();
        PreenchimentosDaInscricao.ParaGravar(existentes, inscricaoId, ["PRIMEIRO"], []).Should().Equal(primeiro);
    }

    [Fact]
    public async Task LinhasAsync_DoisFormularios_AtribuiCadaLinhaAoFormularioDoDadoOuGrupo()
    {
        Inscricao inscricao = CriarInscricao();
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], Agora);
        LinhasDaInscricao linhas = await _traducao.LinhasAsync(ConteudoParaGravar.Da(inscricao), preenchimentos, CancellationToken.None);
        Guid primeiro = preenchimentos.Single(p => p.FormularioCodigo == "PRIMEIRO").Id;
        Guid segundo = preenchimentos.Single(p => p.FormularioCodigo == "SEGUNDO").Id;
        linhas.Respostas.Single(r => r.DadoCodigo == ConjuntoBasicoDaInscricao.Cpf).PreenchimentoId.Should().Be(primeiro);
        linhas.Respostas.Single(r => r.DadoCodigo == "CALCULADO").PreenchimentoId.Should().Be(segundo);
        linhas.Respostas.Single(r => r.DadoCodigo == "PESSOA").PreenchimentoId.Should().Be(segundo);
        linhas.Enderecos.Single().PreenchimentoId.Should().Be(segundo);
        linhas.Ocorrencias.Single().PreenchimentoId.Should().Be(segundo);
    }

    [Fact]
    public async Task LinhasAsync_DadoSemFormulario_RecusaSemExporResposta()
    {
        Inscricao inscricao = CriarInscricao(semProdutor: true);
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], Agora);
        Func<Task> gravar = async () => await _traducao.LinhasAsync(ConteudoParaGravar.Da(inscricao), preenchimentos, CancellationToken.None);
        Exception? erro = await Record.ExceptionAsync(gravar);
        erro.Should().BeOfType<InvalidOperationException>();
        erro!.Message.Should().Contain("CALCULADO").And.Contain(inscricao.Id.ToString()).And.NotContain("valor reservado");
    }

    [Fact]
    public void Garantir_InscricaoEnviada_MarcaRascunhoEPreservaEnviado()
    {
        Inscricao inscricao = CriarInscricao(enviada: true);
        List<PreenchimentoDoFormularioRecord> anteriores = PreenchimentosDaInscricao.Preparar(CriarInscricao(), [], Agora);
        anteriores[0].Situacao = SituacaoDoPreenchimento.Enviado;
        anteriores[0].EnviadoEm = Agora.AddDays(-1);
        List<PreenchimentoDoFormularioRecord> resultado = PreenchimentosDaInscricao.Preparar(inscricao, anteriores, Agora);
        PreenchimentosDaInscricao.Atualizar(inscricao, resultado, Agora, Agora, ["PRIMEIRO", "SEGUNDO"]);
        resultado[0].EnviadoEm.Should().Be(Agora.AddDays(-1));
        resultado[1].Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        resultado[1].EnviadoEm.Should().Be(Agora);
        resultado[1].EnviadoPor.Should().Be(inscricao.Titular.ContaId);
    }

    [Fact]
    public void Atualizar_PreenchimentoCriadoNoEnvio_SeparaInstanteDeAuditoriaDoEnvio()
    {
        Inscricao inscricao = CriarInscricao(enviada: true);
        DateTimeOffset persistencia = Agora.AddMinutes(1);
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], persistencia);
        PreenchimentosDaInscricao.Atualizar(inscricao, preenchimentos, persistencia, Agora, ["PRIMEIRO"]);
        PreenchimentoDoFormularioRecord enviado = preenchimentos.Single(p => p.FormularioCodigo == "PRIMEIRO");
        enviado.CreatedAt.Should().Be(persistencia);
        enviado.UpdatedAt.Should().Be(persistencia);
        enviado.EnviadoEm.Should().Be(Agora);
    }

    [Fact]
    public void Atualizar_FormularioSomenteDeDocumentosEnviado_MarcaComoEnviado()
    {
        Inscricao inscricao = CriarInscricao(enviada: true);
        PreenchimentoDoFormularioRecord preenchimento = new()
        {
            FormularioCodigo = "DOCUMENTOS",
            FaseChave = "FASE_DOCUMENTOS",
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
        };
        PreenchimentosDaInscricao.Atualizar(inscricao, [preenchimento], Agora, Agora, ["DOCUMENTOS"]);
        preenchimento.Situacao.Should().Be(SituacaoDoPreenchimento.Enviado);
        preenchimento.FaseChave.Should().Be("FASE_DOCUMENTOS");
        preenchimento.EnviadoEm.Should().Be(Agora);
        preenchimento.EnviadoPor.Should().Be(inscricao.Titular.ContaId);
    }

    [Theory]
    [InlineData("DOCUMENTOS", false)]
    [InlineData("SEGUNDO", true)]
    public void Atualizar_FormularioForaDaInscricao_MantemRascunho(string codigo, bool temRespostas)
    {
        Inscricao inscricao = CriarInscricao(enviada: true);
        PreenchimentoDoFormularioRecord preenchimento = new()
        {
            FormularioCodigo = codigo,
            FaseChave = "FASE",
            Motivo = MotivoDoPreenchimento.Formulario,
            Situacao = SituacaoDoPreenchimento.Rascunho,
        };
        PreenchimentosDaInscricao.Atualizar(inscricao, [preenchimento], Agora, Agora, ["PRIMEIRO"]);
        preenchimento.Situacao.Should().Be(SituacaoDoPreenchimento.Rascunho);
        preenchimento.EnviadoEm.Should().BeNull();
        preenchimento.EnviadoPor.Should().BeNull();
        inscricao.Formulario.FormulariosDasRespostas.FaseDoFormulario(codigo).Should().Be(temRespostas ? "FASE_2" : null);
    }

    [Fact]
    public void Garantir_Rascunho_AcompanhaVersaoAdotada()
    {
        Inscricao inscricao = CriarInscricao();
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], Agora);
        Guid versaoAnterior = Guid.CreateVersion7();
        preenchimentos.ForEach(p => p.VersaoConfiguracaoId = versaoAnterior);
        PreenchimentosDaInscricao.Atualizar(inscricao, preenchimentos, Agora.AddDays(1), Agora.AddDays(1), []);
        preenchimentos.Should().OnlyContain(p => p.VersaoConfiguracaoId == inscricao.Formulario.VersaoFormularioId);
        preenchimentos.Should().OnlyContain(p => p.UpdatedAt == Agora.AddDays(1));
    }

    [Fact]
    public void CopiarConteudo_FormularioAlterado_AtualizaPreenchimentoDaRespostaEDoEndereco()
    {
        Guid id = Guid.CreateVersion7();
        RespostaDaInscricaoRecord resposta = new();
        EnderecoDaInscricaoRecord endereco = new();
        ValorGravadoDaResposta.CopiarConteudo(new RespostaDaInscricaoRecord { PreenchimentoId = id }, resposta);
        EnderecoGravadoDaInscricao.CopiarConteudo(new EnderecoDaInscricaoRecord { PreenchimentoId = id }, endereco);
        resposta.PreenchimentoId.Should().Be(id);
        endereco.PreenchimentoId.Should().Be(id);
    }

    [Fact]
    public async Task InscricaoAsync_RespostaCalculadaDaPessoa_NaoIncluiNasRespostasInformadas()
    {
        Inscricao inscricao = CriarInscricao();
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], Agora);
        LinhasDaInscricao linhas = await _traducao.LinhasAsync(ConteudoParaGravar.Da(inscricao), preenchimentos, CancellationToken.None);
        OcorrenciaDeGrupoDaInscricaoRecord pessoa = linhas.Ocorrencias.Single();
        linhas.Respostas.Add(new RespostaDaInscricaoRecord { PreenchimentoId = pessoa.PreenchimentoId, OcorrenciaId = pessoa.Id, DadoCodigo = "IDADE", Origem = OrigemDaResposta.Calculada, Tipo = TipoDoValorDeResposta.Numero, ValorNumero = 18 });
        InscricaoRecord registro = new() { Id = inscricao.Id, CreatedAt = Agora };
        TraducaoDaInscricao.PreencherRegistro(registro, inscricao, new byte[32]);
        Inscricao lida = await _traducao.InscricaoAsync(registro, linhas, CancellationToken.None);
        lida.Formulario.Preenchimento.Grupos["FAMILIA"].Single().Respostas.Keys.Should().Contain("PESSOA").And.NotContain("IDADE");
        lida.Formulario.Derivados["CALCULADO"].GetString().Should().Be("valor reservado");
    }

    [Fact]
    public async Task InscricaoAsync_LinhasGravadas_PreservaFormulariosNaNovaGravacao()
    {
        Inscricao inscricao = CriarInscricao();
        List<PreenchimentoDoFormularioRecord> preenchimentos = PreenchimentosDaInscricao.Preparar(inscricao, [], Agora);
        LinhasDaInscricao linhas = await _traducao.LinhasAsync(ConteudoParaGravar.Da(inscricao), preenchimentos, CancellationToken.None);
        InscricaoRecord registro = new() { Id = inscricao.Id, CreatedAt = Agora };
        TraducaoDaInscricao.PreencherRegistro(registro, inscricao, new byte[32]);
        Inscricao lida = await _traducao.InscricaoAsync(registro, linhas, CancellationToken.None);
        lida.Formulario.FormulariosDasRespostas.FaseDoFormulario("PRIMEIRO").Should().Be("FASE_1");
        lida.Formulario.FormulariosDasRespostas.FormularioDoGrupo("FAMILIA").Should().Be("SEGUNDO");
        LinhasDaInscricao novamente = await _traducao.LinhasAsync(ConteudoParaGravar.Da(lida), preenchimentos, CancellationToken.None);
        novamente.Respostas.Select(r => (r.DadoCodigo, r.PreenchimentoId)).Should().BeEquivalentTo(linhas.Respostas.Select(r => (r.DadoCodigo, r.PreenchimentoId)));
        novamente.Enderecos.Single().PreenchimentoId.Should().Be(linhas.Enderecos.Single().PreenchimentoId);
        novamente.Ocorrencias.Single().PreenchimentoId.Should().Be(linhas.Ocorrencias.Single().PreenchimentoId);
    }

    private static Inscricao CriarInscricao(bool semProdutor = false, bool enviada = false)
    {
        Cpf cpf = PersonasDeTeste.KevinCarvalho;
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(Guid.CreateVersion7(), Conteudo(cpf.Valor),
            new Dictionary<string, JsonElement> { ["CALCULADO"] = JsonSerializer.SerializeToElement("valor reservado") },
            Definicoes(), Mapa(semProdutor));
        return Inscricao.Reidratar(Guid.CreateVersion7(), Guid.CreateVersion7(),
            TitularDaInscricao.Reidratar(cpf, "conta-ficticia", "emissor-ficticio"),
            EstadoDaInscricao.Reidratar(enviada ? SituacaoInscricao.Enviada : SituacaoInscricao.Rascunho, null, null),
            formulario, 1, new DatasDeGravacaoDaInscricao(Agora, null));
    }

    private static PreenchimentoDoCandidato Conteudo(string cpf) => PreenchimentoDoCandidato.Criar(
        OpcoesDeCursoDaInscricao.Reidratar(null, null),
        new Dictionary<string, JsonElement> { [ConjuntoBasicoDaInscricao.Cpf] = JsonSerializer.SerializeToElement(cpf) },
        new Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>>
        {
            ["FAMILIA"] = [new OcorrenciaDeGrupoInscricao("pessoa-1", new Dictionary<string, JsonElement>
            {
                ["PESSOA"] = JsonSerializer.SerializeToElement("nome ficticio"),
                ["ENDERECO"] = JsonSerializer.SerializeToElement(new { logradouro = "Rua ficticia" }),
            })],
        }, []);

    private static Dictionary<string, DefinicaoDaResposta> Definicoes() => new()
    {
        [ConjuntoBasicoDaInscricao.Cpf] = new(TipoDoValorDeResposta.Texto, false, false),
        ["PESSOA"] = new(TipoDoValorDeResposta.Texto, false, false),
        ["CALCULADO"] = new(TipoDoValorDeResposta.Texto, false, false),
        ["ENDERECO"] = new(TipoDoValorDeResposta.Endereco, false, false),
    };

    private static FormulariosDasRespostas Mapa(bool semProdutor)
    {
        Dictionary<string, string> dados = new()
        {
            [ConjuntoBasicoDaInscricao.Cpf] = "PRIMEIRO",
            ["PESSOA"] = "SEGUNDO",
            ["ENDERECO"] = "SEGUNDO",
        };
        if (!semProdutor)
        {
            dados.Add("CALCULADO", "SEGUNDO");
        }

        return new FormulariosDasRespostas(dados, new Dictionary<string, string> { ["FAMILIA"] = "SEGUNDO" },
            new Dictionary<string, string> { ["PRIMEIRO"] = "FASE_1", ["SEGUNDO"] = "FASE_2" });
    }
}
