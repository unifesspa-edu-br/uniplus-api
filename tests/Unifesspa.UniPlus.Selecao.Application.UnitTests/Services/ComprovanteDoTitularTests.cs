namespace Unifesspa.UniPlus.Selecao.Application.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Kernel.Tempo;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Selecao.Application.Abstractions;
using Unifesspa.UniPlus.Selecao.Application.DTOs.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.Services.Comprovantes;
using Unifesspa.UniPlus.Selecao.Application.UnitTests.TestSupport;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static ComprovanteDeTeste;

/// <summary>
/// O cabeçalho, o cartão do candidato e as respostas do comprovante do titular: o cartão não repete as respostas, o que é
/// sensível sai na seção do formulário e os identificadores dependem de quem lê.
/// </summary>
public sealed class ComprovanteDoTitularTests
{
    private static string RotuloDoBasico(string dadoCodigo) =>
        FormularioDeTeste.DadosBasicos().Single(f => f.DadoCodigo == dadoCodigo).Rotulo;

    private static List<DadoColetado> BasicosE(params DadoColetado[] outros) => [.. FormularioDeTeste.DadosBasicos(), .. outros];

    [Fact(DisplayName = "O cabeçalho copia a posição do comprovante e o envio, e o rótulo do item é o da versão")]
    public void Montar_Cabecalho_CopiaPosicaoEEnvio()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas(("APELIDO", "Nanda")));

        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante, Envelope([Texto("APELIDO", "Como prefere ser chamada")]), numero: 1, total: 3);

        ConferirCabecalho(dto, inscricao, comprovante);
        TodosOsItens(dto).Should().ContainSingle(i => i.Rotulo == "Como prefere ser chamada").Which.Valor!.Value.GetString().Should().Be("Nanda");
    }

    [Fact(DisplayName = "O envio se lê no fuso institucional, com o id e o nome do domínio")]
    public void Montar_Envio_TrazOFusoInstitucional()
    {
        Inscricao inscricao = UmaInscricao();

        ComprovanteDaInscricaoDto dto = Montar(inscricao, Emitir(inscricao, Respostas()), Envelope());

        dto.Inscricao.Envio.FusoHorario.Id.Should().Be(FusoInstitucional.ZoneId);
        dto.Inscricao.Envio.FusoHorario.Nome.Should().Be(FusoInstitucional.Nome);
    }

    [Fact(DisplayName = "O último comprovante vale e não aponta seguinte; o do meio aponta os dois vizinhos")]
    public void Montar_Vizinhos()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas());
        EnvelopeReidratado envelope = Envelope();

        ComprovanteDaInscricaoDto ultimo = Montar(inscricao, comprovante, envelope, numero: 3, total: 3);
        ComprovanteDaInscricaoDto meio = Montar(inscricao, comprovante, envelope, numero: 2, total: 3);

        ultimo.Inscricao.Vale.Should().BeTrue();
        ultimo.Inscricao.NumeroAnterior.Should().Be(2);
        ultimo.Inscricao.NumeroSeguinte.Should().BeNull();
        meio.Inscricao.Vale.Should().BeFalse();
        (meio.Inscricao.NumeroAnterior, meio.Inscricao.NumeroSeguinte).Should().Be((1, 3));
    }

    [Fact(DisplayName = "O cartão traz o nome civil, o nome social só de quem usa e o CPF mascarado e completo ao dono")]
    public void Montar_Cartao_NomeSocialCondicional()
    {
        Cpf cpf = PersonasDeTeste.FernandaDrumond;
        Inscricao inscricao = UmaInscricao(cpf);
        EnvelopeReidratado envelope = Envelope(BasicosE());

        ComprovanteDaInscricaoDto comNome = Montar(inscricao, Emitir(inscricao, Respostas(("DESEJA_NOME_SOCIAL", true)), sensiveis: Respostas(
            ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond))), envelope);
        ComprovanteDaInscricaoDto semNome = Montar(inscricao, Emitir(inscricao, Respostas(("DESEJA_NOME_SOCIAL", false)), sensiveis: Respostas(
            ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond))), envelope);

        comNome.Candidato.Should().Be(new CandidatoDoComprovanteDto(
            PersonasDeTeste.NomeFernandaDrumond, PersonasDeTeste.NomeSocialFernandaDrumond, UsaNomeSocial: true, cpf.Mascarado, cpf.Valor));
        JsonSerializer.Serialize(comNome).Should().NotContain("Não informado");
        semNome.Candidato.Should().Be(new CandidatoDoComprovanteDto(
            PersonasDeTeste.NomeFernandaDrumond, NomeSocial: null, UsaNomeSocial: false, cpf.Mascarado, cpf.Valor));
    }

    [Fact(DisplayName = "Os três dados do nome ficam só no cartão e não se repetem nas seções")]
    public void Montar_DadosDoNome_NaoSeRepetemNasSecoes()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas(
            ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("DESEJA_NOME_SOCIAL", true), ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond),
            ("APELIDO", "Nanda")));
        string[] rotulosDoNome = RotulosDoNome();

        ComprovanteDaInscricaoDto dto = Montar(
            inscricao, comprovante, Envelope(BasicosE(Texto("APELIDO", "Apelido", ordem: FormularioDeTeste.PrimeiraOrdemDeInscricao))));

        rotulosDoNome.Should().Contain("Nome completo");
        TodosOsItens(dto).Select(static i => i.Rotulo).Should().Contain("Apelido").And.NotContain(rotulosDoNome);
    }

    [Fact(DisplayName = "As respostas de cifra individual saem cada uma na seção do formulário a que pertence, com o valor")]
    public void Montar_Sensiveis_SaemNaSecaoDoFormulario()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(
            inscricao,
            Respostas(("APELIDO", "Nanda")),
            sensiveis: Respostas(("IDENTIDADE_GENERO", "CIS"), ("ORIENTACAO_SEXUAL", "HETEROSSEXUAL")));
        EnvelopeReidratado envelope = Envelope(BasicosE(Texto("APELIDO", "Apelido", ordem: FormularioDeTeste.PrimeiraOrdemDeInscricao)));

        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante, envelope);

        ConferirItensSensiveis(dto);
    }

    [Fact]
    public void Montar_Unidade_NaoCarregaIdentificadoresCifrados()
    {
        Inscricao inscricao = InscricaoComDefinicoesDeDocumentos();
        ComprovanteInscricao comprovante = ComIdentificadores(inscricao);
        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante, EnvelopeComDocumentos(), visao: VisaoDoComprovante.Unidade);

        string json = JsonSerializer.Serialize(dto);
        json.Should().NotContain(PersonasDeTeste.FernandaDrumond.Valor).And.NotContain("RG-EXEMPLO").And.NotContain("DOC-EXEMPLO")
            .And.NotContain(nameof(CandidatoDoComprovanteDto.CpfCompleto));
        TodosOsItens(dto).Should().NotContain(i => i.Rotulo == "Número do documento" || i.Rotulo == RotuloDoBasico("RG_NUMERO"));
    }

    [Fact]
    public void Montar_Titular_ExibeDocumentosECpfMascarado()
    {
        Inscricao inscricao = InscricaoComDefinicoesDeDocumentos();
        ComprovanteDaInscricaoDto dto = Montar(inscricao, ComIdentificadores(inscricao), EnvelopeComDocumentos());

        TodosOsItens(dto).Single(i => i.Rotulo == "Número do documento").Valor!.Value.GetString().Should().Be("DOC-EXEMPLO");
        TodosOsItens(dto).Single(i => i.Rotulo == RotuloDoBasico("RG_NUMERO")).Valor!.Value.GetString().Should().Be("RG-EXEMPLO");
        TodosOsItens(dto).Single(i => i.Rotulo == RotuloDoBasico("CPF")).Valor!.Value.GetString().Should().Be(PersonasDeTeste.FernandaDrumond.Mascarado);
    }

    private static Inscricao InscricaoComDefinicoesDeDocumentos()
    {
        Inscricao inscricao = UmaInscricao();
        FormularioDaInscricao original = inscricao.Formulario;
        Dictionary<string, DefinicaoDaResposta> definicoes = new(original.DefinicoesDasRespostas, StringComparer.Ordinal)
        {
            ["RG_NUMERO"] = DefinicaoDaResposta.De(TipoDeCampo.Texto, "IDENTIFICADOR"),
            ["DOCUMENTO_IDENTIFICACAO_NUMERO"] = DefinicaoDaResposta.De(TipoDeCampo.Texto, "IDENTIFICADOR"),
        };
        FormularioDaInscricao formulario = FormularioDaInscricao.Reidratar(original.VersaoFormularioId, original.Preenchimento,
            original.Derivados, definicoes, original.FormulariosDasRespostas);
        return Inscricao.Reidratar(inscricao.Id, inscricao.ProcessoSeletivoId, inscricao.Titular, inscricao.Estado,
            formulario, inscricao.Revisao, new DatasDeGravacaoDaInscricao(default, null));
    }

    private static ComprovanteInscricao ComIdentificadores(Inscricao inscricao) => Emitir(inscricao, Respostas(), sensiveis: Respostas(
        ("CPF", PersonasDeTeste.FernandaDrumond.Valor), ("RG_NUMERO", "RG-EXEMPLO"), ("DOCUMENTO_IDENTIFICACAO_NUMERO", "DOC-EXEMPLO")));

    private static EnvelopeReidratado EnvelopeComDocumentos() => Envelope(BasicosE(
        Texto("DOCUMENTO_IDENTIFICACAO_NUMERO", "Número do documento", FormularioDeTeste.PrimeiraOrdemDeInscricao, "IDENTIFICADOR")));

    [Fact]
    public void Montar_Unidade_PreservaSensiveisESuprimeNomes()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas(("DESEJA_NOME_SOCIAL", true)), sensiveis: Respostas(
            ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond),
            ("IDENTIDADE_GENERO", "CIS"), ("ORIENTACAO_SEXUAL", "HETEROSSEXUAL"), ("RG_NUMERO", "RG-EXEMPLO")));
        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante, Envelope(BasicosE()), visao: VisaoDoComprovante.Unidade);

        dto.Candidato.NomeCivil.Should().BeEmpty();
        dto.Candidato.NomeSocial.Should().BeNull();
        JsonSerializer.Serialize(dto).Should().NotContain("RG-EXEMPLO").And.NotContain(PersonasDeTeste.NomeFernandaDrumond);
        ConferirGeneroEOrientacao(dto);
    }

    [Fact]
    public void Montar_Unidade_IdentificadoresNaoAparecemNoJson()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas(("DESEJA_NOME_SOCIAL", true)), sensiveis: Respostas(
            ("NOME", PersonasDeTeste.NomeFernandaDrumond), ("NOME_SOCIAL", PersonasDeTeste.NomeSocialFernandaDrumond),
            ("RG_NUMERO", "RG-EXEMPLO"), ("IDENTIDADE_GENERO", "CIS"), ("ORIENTACAO_SEXUAL", "HETEROSSEXUAL")));
        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante, Envelope(BasicosE()), visao: VisaoDoComprovante.Unidade);

        string json = JsonSerializer.Serialize(dto);
        json.Should().NotContain(PersonasDeTeste.NomeFernandaDrumond).And.NotContain(PersonasDeTeste.NomeSocialFernandaDrumond)
            .And.NotContain("RG-EXEMPLO").And.Contain("CIS").And.Contain("HETEROSSEXUAL");
        ConferirGeneroEOrientacao(dto);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Montar_ComprovanteAntigo_VisoesPreservamConteudo(bool temSensiveis)
    {
        Inscricao inscricao = UmaInscricao();
        Dictionary<string, JsonElement> sensiveis = temSensiveis
            ? Respostas(("IDENTIDADE_GENERO", "CIS"), ("ORIENTACAO_SEXUAL", "HETEROSSEXUAL")) : Respostas();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas(), sensiveis: sensiveis);
        EnvelopeReidratado versaoPublicada = Envelope(BasicosE());

        ConferirComprovanteAntigo(Montar(inscricao, comprovante, versaoPublicada), temSensiveis, PersonasDeTeste.FernandaDrumond.Valor);
        ConferirComprovanteAntigo(Montar(inscricao, comprovante, versaoPublicada, visao: VisaoDoComprovante.Unidade), temSensiveis, cpfCompleto: null);
    }

    private static void ConferirComprovanteAntigo(ComprovanteDaInscricaoDto dto, bool temSensiveis, string? cpfCompleto)
    {
        dto.Candidato.Should().Be(new CandidatoDoComprovanteDto("", null, false, PersonasDeTeste.FernandaDrumond.Mascarado, cpfCompleto));
        dto.Formulario.Secoes.Select(static s => (s.Codigo, s.Titulo)).Should().Equal(
            temSensiveis ? [("DADOS_BASICOS", "Dados do candidato")] : []);
        TodosOsItens(dto).Select(static i => (i.Rotulo, Valor: i.Valor!.Value.GetProperty("codigo").GetString())).Should().Equal(
            temSensiveis ? [("Identidade de gênero", "CIS"), ("Orientação sexual", "HETEROSSEXUAL")] : []);
        dto.Formulario.Secoes.SelectMany(static s => s.Grupos).Should().BeEmpty();
        dto.Formulario.Derivados.Should().BeEmpty();
    }

    private static void ConferirGeneroEOrientacao(ComprovanteDaInscricaoDto dto)
    {
        TodosOsItens(dto).Select(static i => (i.Rotulo, Valor: i.Valor!.Value.GetProperty("codigo").GetString())).Should().Equal(
            ("Identidade de gênero", "CIS"), ("Orientação sexual", "HETEROSSEXUAL"));
    }

    [Fact(DisplayName = "As ocorrências do grupo se chamam Você (candidato) e Integrante n, na ordem do envio")]
    public void Montar_TitulosDasOcorrencias()
    {
        GrupoColetado composicao = GrupoDeComposicao();
        Inscricao inscricao = UmaInscricao();
        Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> grupos = OcorrenciasDaFamilia();

        ComprovanteDaInscricaoDto dto = Montar(inscricao, Emitir(inscricao, Respostas(), grupos: grupos), Envelope(grupos: [composicao]));

        dto.Formulario.Secoes.SelectMany(static s => s.Grupos).Single().Ocorrencias.Select(static o => o.Titulo)
            .Should().Equal("Integrante 1", "Você (candidato)", "Integrante 2");
    }

    [Theory(DisplayName = "O nome informado do familiar titula a ficha dele, ao dono e a quem opera o processo, que já o lê entre as respostas")]
    [InlineData(VisaoDoComprovante.Titular)]
    [InlineData(VisaoDoComprovante.Unidade)]
    public void Montar_FamiliarComNome_TituloIgualAResposta(VisaoDoComprovante visao)
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, Respostas(), grupos: OcorrenciasDaFamilia("NOME_MEMBRO_FAMILIA"));

        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante, Envelope(grupos: [GrupoDeComposicao("NOME_MEMBRO_FAMILIA")]), visao: visao);

        IReadOnlyList<OcorrenciaDoComprovanteDto> familia = dto.Formulario.Secoes.SelectMany(static s => s.Grupos).Single().Ocorrencias;
        familia.Select(static o => o.Titulo).Should().Equal(PersonasDeTeste.Candidatas[2].Nome, "Você (candidato)", PersonasDeTeste.NomeKevinCarvalho);
        familia[2].Itens.Select(static i => i.Valor!.Value.ToString()).Should().Contain(PersonasDeTeste.NomeKevinCarvalho);
        dto.Inscricao.Envio.HashIntegridade.Should().Be(comprovante.HashIntegridade);
    }

    [Theory(DisplayName = "A pergunta, o grupo e a pergunta seguinte saem na ordem do formulário nas duas visões")]
    [InlineData(VisaoDoComprovante.Titular)]
    [InlineData(VisaoDoComprovante.Unidade)]
    public void Montar_OrdemDaSecao_SaiNaVisao(VisaoDoComprovante visao)
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, RespostasDeOrdem(), grupos: OcorrenciasDaFamilia());
        int primeira = FormularioDeTeste.PrimeiraOrdemDeInscricao;

        SecaoDoComprovanteDto dados = SecaoDosDados(Montar(inscricao, comprovante,
            EnvelopeDeOrdem(primeira, primeira + 1, primeira + 2), visao: visao));

        dados.Itens.Select(static i => i.Ordem).Should().Equal(primeira, primeira + 2);
        dados.Grupos.Select(static g => g.Ordem).Should().Equal(primeira + 1);
    }

    [Fact(DisplayName = "A mesma inscrição montada com duas versões traz a ordem de cada versão")]
    public void Montar_DuasVersoes_TrazAOrdemDeCadaVersao()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, RespostasDeOrdem(), grupos: OcorrenciasDaFamilia());
        int primeira = FormularioDeTeste.PrimeiraOrdemDeInscricao;

        SecaoDoComprovanteDto versaoA = SecaoDosDados(Montar(inscricao, comprovante, EnvelopeDeOrdem(primeira, primeira + 1, primeira + 2)));
        SecaoDoComprovanteDto versaoB = SecaoDosDados(Montar(inscricao, comprovante, EnvelopeDeOrdem(primeira + 11, primeira + 10, primeira + 12)));

        versaoA.Itens.Select(static i => i.Ordem).Should().Equal(primeira, primeira + 2);
        versaoA.Grupos.Select(static g => g.Ordem).Should().Equal(primeira + 1);
        versaoB.Itens.Select(static i => i.Ordem).Should().Equal(primeira + 11, primeira + 12);
        versaoB.Grupos.Select(static g => g.Ordem).Should().Equal(primeira + 10);
    }

    [Fact(DisplayName = "Montar o comprovante não muda o código de integridade do que foi emitido")]
    public void Montar_NaoMudaOCodigoDeIntegridade()
    {
        Inscricao inscricao = UmaInscricao();
        ComprovanteInscricao comprovante = Emitir(inscricao, RespostasDeOrdem(), grupos: OcorrenciasDaFamilia());
        string emitido = comprovante.HashIntegridade;

        ComprovanteDaInscricaoDto dto = Montar(inscricao, comprovante,
            EnvelopeDeOrdem(FormularioDeTeste.PrimeiraOrdemDeInscricao, FormularioDeTeste.PrimeiraOrdemDeInscricao + 1, FormularioDeTeste.PrimeiraOrdemDeInscricao + 2));

        dto.Inscricao.Envio.HashIntegridade.Should().Be(emitido);
        comprovante.HashIntegridade.Should().Be(emitido);
        comprovante.IntegridadeConfere().Should().BeTrue();
    }

    private static Dictionary<string, JsonElement> RespostasDeOrdem() =>
        Respostas(("PRIMEIRA", "primeira"), ("TERCEIRA", "terceira"));

    private static EnvelopeReidratado EnvelopeDeOrdem(int primeira, int grupo, int terceira) =>
        Envelope([
            Texto("PRIMEIRA", "Primeira", primeira),
            Texto("TERCEIRA", "Terceira", terceira),
        ], grupos: [GrupoDeComposicao(ordem: grupo)]);

    private static SecaoDoComprovanteDto SecaoDosDados(ComprovanteDaInscricaoDto dto) =>
        dto.Formulario.Secoes.Single(static s => s.Codigo == FormularioDeTeste.Secao);

    private static void ConferirCabecalho(ComprovanteDaInscricaoDto dto, Inscricao inscricao, ComprovanteInscricao comprovante)
    {
        dto.Inscricao.InscricaoId.Should().Be(inscricao.Id);
        dto.Inscricao.Numero.Should().Be(1);
        dto.Inscricao.Total.Should().Be(3);
        dto.Inscricao.Vale.Should().BeFalse();
        dto.Inscricao.NumeroAnterior.Should().BeNull();
        dto.Inscricao.NumeroSeguinte.Should().Be(2);
        dto.Processo.NomeDoProcesso.Should().Be("PSS Medicina 2027");
        dto.Inscricao.Envio.NumeroInscricao.Should().Be("00000001");
        dto.Inscricao.Envio.EnviadoEm.Should().Be(Instante);
        dto.Inscricao.Envio.HashIntegridade.Should().Be(comprovante.HashIntegridade);
    }


    private static string[] RotulosDoNome() =>
    [
        RotuloDoBasico(ConjuntoBasicoDaInscricao.Nome),
        RotuloDoBasico(ConjuntoBasicoDaInscricao.DesejaNomeSocial),
        RotuloDoBasico(ConjuntoBasicoDaInscricao.NomeSocial),
    ];


    private static void ConferirItensSensiveis(ComprovanteDaInscricaoDto dto)
    {
        SecaoDoComprovanteDto basicos = dto.Formulario.Secoes.Single(static s => s.Codigo == ConjuntoBasicoDaInscricao.CodigoDaSecao);
        basicos.Itens.Select(static i => i.Rotulo).Should().Equal(RotuloDoBasico("IDENTIDADE_GENERO"), RotuloDoBasico("ORIENTACAO_SEXUAL"));
        basicos.Itens[0].Valor!.Value.GetProperty("codigo").GetString().Should().Be("CIS");
        basicos.Itens[1].Valor!.Value.GetProperty("codigo").GetString().Should().Be("HETEROSSEXUAL");
        dto.Formulario.Secoes.Where(static s => s.Codigo != ConjuntoBasicoDaInscricao.CodigoDaSecao).SelectMany(static s => s.Itens)
            .Select(static i => i.Rotulo).Should().Equal("Apelido");
    }


    private static GrupoColetado GrupoDeComposicao(string codigoDoNome = "NOME_MEMBRO", int ordem = 1)
    {
        DadoColetado parentesco = DadoColetadoDeTeste.Coletando("PARENTESCO_MEMBRO_FAMILIA", 0)
            .ComRotulo("Parentesco")
            .DeTexto("LIVRE")
            .ComObrigatoriedade(Obrigatoriedade.Sempre)
            .Construir();
        return GrupoColetadoDeTeste.Agrupando("COMPOSICAO_FAMILIAR", ordem)
            .ComOcorrencias(1, null)
            .IncluindoOCandidato()
            .ComCampos(parentesco, Texto(codigoDoNome, "Nome do membro", 1))
            .Construir();
    }


    private static Dictionary<string, IReadOnlyList<OcorrenciaDeGrupoInscricao>> OcorrenciasDaFamilia(string codigoDoNome = "NOME_MEMBRO")
    {
        return new(StringComparer.Ordinal)
        {
            ["COMPOSICAO_FAMILIAR"] =
            [
                new("m1", Respostas(("PARENTESCO_MEMBRO_FAMILIA", "MAE"), (codigoDoNome, PersonasDeTeste.Candidatas[2].Nome))),
                new("m2", Respostas(("PARENTESCO_MEMBRO_FAMILIA", "PROPRIO_CANDIDATO"), (codigoDoNome, PersonasDeTeste.NomeFernandaDrumond))),
                new("m3", Respostas(("PARENTESCO_MEMBRO_FAMILIA", "IRMAO"), (codigoDoNome, PersonasDeTeste.NomeKevinCarvalho))),
            ],
        };
    }

}
