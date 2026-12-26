namespace Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services;

using System.Text.Json;

using AwesomeAssertions;

using Unifesspa.UniPlus.Kernel.Domain.ValueObjects;
using Unifesspa.UniPlus.Regras.Enums;
using Unifesspa.UniPlus.Regras.Formularios;
using Unifesspa.UniPlus.Regras.ValueObjects;
using Unifesspa.UniPlus.Selecao.Domain.Entities;
using Unifesspa.UniPlus.Selecao.Domain.Enums;
using Unifesspa.UniPlus.Selecao.Domain.ProcessosSeletivos.Cronograma;
using Unifesspa.UniPlus.Selecao.Domain.Services;
using Unifesspa.UniPlus.Selecao.Domain.ValueObjects;
using Unifesspa.UniPlus.Testes.Compartilhado;

using static Unifesspa.UniPlus.Selecao.Domain.UnitTests.Services.ApoioDaAvaliacaoDosDocumentos;

/// <summary>
/// Os grupos de comprovação na avaliação dos documentos da inscrição: o grupo que exige todos os documentos, o grupo dentro de grupo,
/// a repetição por membro e a alternativa dispensada quando o grupo é atendido.
/// </summary>
public sealed class GruposDeComprovacaoNaAvaliacaoDosDocumentosTests
{
    [Fact(DisplayName = "CNH e comprovante compartilham o grupo que exige ambos dentro do grupo alternativo")]
    public void ESobOu_OsDoisDocumentosDividemOE()
    {
        DocumentoExigido rg = Geral(), cnh = Geral(), comprovante = Geral();
        RegraDeComprovacao conjunto = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.TodosOsItens, null, null), 1, [], [RegraDeComprovacao.CriarRegraDeDocumento(cnh, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(comprovante, 1).Value!]).Value!;
        RegraDeComprovacao identidade = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(rg, 0).Value!, conjunto]).Value!;

        Dictionary<Guid, IReadOnlyList<GrupoDeComprovacao>> grupos = GruposPorDocumento(ComRegrasSemGrupo([identidade]));

        grupos[rg.Id].Should().Equal(new GrupoDeComprovacao(identidade.Id, FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null));
        grupos[cnh.Id].Should().Equal(new GrupoDeComprovacao(identidade.Id, FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), new GrupoDeComprovacao(conjunto.Id, FormaDeComprovacao.TodosOsItens, null, null));
        grupos[comprovante.Id].Should().Equal(grupos[cnh.Id], "os dois são uma alternativa só, e não duas");
    }

    [Fact(DisplayName = "Quando um grupo contém outro, cada documento traz os dois grupos, do mais externo ao mais interno")]
    public void GrupoDentroDeGrupo_TrazOsDoisGrupos()
    {
        DocumentoExigido a = Geral(), b = Geral(), c = Geral();
        RegraDeComprovacao interno = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 1, [], [RegraDeComprovacao.CriarRegraDeDocumento(b, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(c, 1).Value!]).Value!;
        RegraDeComprovacao externo = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(a, 0).Value!, interno]).Value!;

        Dictionary<Guid, IReadOnlyList<GrupoDeComprovacao>> grupos = GruposPorDocumento(ComRegrasSemGrupo([externo]));

        grupos[a.Id].Should().Equal(new GrupoDeComprovacao(externo.Id, FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null));
        grupos[b.Id].Should().Equal(new GrupoDeComprovacao(externo.Id, FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), new GrupoDeComprovacao(interno.Id, FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null));
        grupos[c.Id].Should().Equal(grupos[b.Id]);
    }

    [Fact(DisplayName = "A repetição pode ser declarada no grupo ou em cada regra de documento")]
    public void Repeticao_DizOndeComeca()
    {
        DocumentoExigido rgX = Geral(), cnhX = Geral(), rgY = Geral(), cnhY = Geral();
        RegraDeComprovacao porMembro = GrupoRepetidoPorMembro(rgX, cnhX);
        RegraDeComprovacao deTodos = GrupoDeRegrasRepetidasPorMembro(rgY, cnhY);

        List<DocumentoAvaliado> documentos = [.. Avaliar(ComRegrasSemGrupo([porMembro, deTodos]), Respostas(), Membros(("m1", true))).Documentos.Itens];

        DocumentoAvaliado x = documentos.Single(d => d.Documento.Id == rgX.Id);
        x.Grupos.Should().Equal(new GrupoDeComprovacao(porMembro.Id, FormaDeComprovacao.QuantidadeMinimaDeItens, 1, Familia));
        x.GrupoDoFormularioParaRepeticao.Should().BeNull("a repetição começa no grupo: cada membro apresenta o RG ou a CNH");
        DocumentoAvaliado y = documentos.Single(d => d.Documento.Id == rgY.Id);
        y.Grupos.Should().Equal(new GrupoDeComprovacao(deTodos.Id, FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null));
        y.GrupoDoFormularioParaRepeticao.Should().Be(Familia, "a repetição começa na regra de documento: RG de todos ou CNH de todos");
    }

    [Fact(DisplayName = "A exigência geral repetida por membro faz do grupo dependência da avaliação, com o que decide se ele aparece")]
    public void RegraDeDocumentoRepetidaSemGatilho_OGrupoEDependencia()
    {
        DocumentoExigido doMembro = Geral();
        PredicadoDnf soComBaixaRenda = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, CondicaoDnf.Criar(BaixaRenda, Operador.Igual, JsonSerializer.SerializeToElement(true)).Value!)]).Value!;

        DependenciasDaAvaliacao dependencias = AvaliacaoDaInscricao.Dependencias(
            ComRegrasSemGrupo([RegraDeComprovacao.CriarRegraDeDocumento(doMembro, 0, grupoDoFormularioParaRepeticao: Familia).Value!], exibicaoDaFamilia: soComBaixaRenda));

        dependencias.Grupos.Should().Equal(Familia);
        dependencias.Dados.Should().Contain(BaixaRenda, "a resposta que mostra o grupo muda a quem se exige");
    }

    [Fact(DisplayName = "O derivado do sistema que decide se o grupo repetido aparece é apurado antes da avaliação")]
    public void ExibicaoDoGrupoRepetido_PedeODerivadoDoSistema()
    {
        PredicadoDnf soParaMenor = PredicadoDnf.CriarDeCondicoesAgrupadas(
            [(1, CondicaoDnf.Criar("FAIXA_ETARIA", Operador.Igual, JsonSerializer.SerializeToElement("MENOR_DE_IDADE")).Value!)]).Value!;

        IReadOnlySet<string> derivados = AvaliacaoDaInscricao.DerivadosDoSistemaCitados(
            ComRegrasSemGrupo([RegraDeComprovacao.CriarRegraDeDocumento(Geral(), 0, grupoDoFormularioParaRepeticao: Familia).Value!], exibicaoDaFamilia: soParaMenor));

        derivados.Should().Contain("FAIXA_ETARIA", "sem ela a consulta não decide se o grupo aparece, e a exigência por membro fica sem resposta");
    }

    private static DocumentoExigido Facultativo() =>
        new Unifesspa.UniPlus.Selecao.Domain.UnitTests.Cenarios.DocumentoExigidoBuilder()
            .ComTipo(new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOCUMENTO", "Documento", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal))
            .ComMomento(new MomentoDaExigencia(ApoioDaAvaliacaoDosDocumentos.FaseDaInscricao.Id, null, FormularioDeTeste.FormularioDaInscricao))
            .ComAplicabilidade(new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []))
            .ComIndeferimento(new IndeferimentoDoDocumento(false, null, []))
            .ComRequisitos(new RequisitosDoDocumento(ApoioDaAvaliacaoDosDocumentos.Qualquer, null, null, null))
            .ComDados(null)
            .Criar().Value!;

    // O primeiro membro envia sempre a certidão; o segundo, os documentos nomeados.
    private static Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> EnviadosPorDoisMembros(
        Dictionary<string, DocumentoExigido> documentos, string[] peloSegundo) =>
        documentos.ToDictionary(static d => d.Value.Id, d => (IReadOnlyList<ApresentacaoDocumento>)
        [
            .. d.Key == "certidao" ? [new ApresentacaoDocumento(Guid.CreateVersion7(), OcorrenciaId: "m1")] : Array.Empty<ApresentacaoDocumento>(),
            .. peloSegundo.Contains(d.Key) ? [new ApresentacaoDocumento(Guid.CreateVersion7(), OcorrenciaId: "m2")] : Array.Empty<ApresentacaoDocumento>(),
        ]);

    private static RegraDeComprovacao CertidaoOuIdentidadeComCpf(Dictionary<string, DocumentoExigido> documentos)
    {
        RegraDeComprovacao identidadeComCpf = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 1, [],
            [
                UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(documentos["cin"], 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(documentos["rg"], 1).Value!),
                RegraDeComprovacao.CriarRegraDeDocumento(documentos["cpf"], 1).Value!,
            ]).Value!;
        return RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(documentos["certidao"], 0).Value!, identidadeComCpf], grupoDoFormularioParaRepeticao: Familia).Value!;
    }

    private static DocumentoExigido PeloArquivoDe(DocumentoExigido origem) => DocumentoExigido.Criar(
        ChaveLocal.Criar("exigencia_pelo_arquivo_de_outra").Value!,
        new DocumentoExigidoDeclarado(
            new CopiaDoTipoDeDocumento(Guid.CreateVersion7(), "DOCUMENTO", "Documento", "CAT", ProtecaoDoDocumentoDeTeste.Pessoal),
            new MomentoDaExigencia(ApoioDaAvaliacaoDosDocumentos.FaseDaInscricao.Id, null, FormularioDeTeste.FormularioDaInscricao),
            new AplicabilidadeDaExigencia(Aplicabilidade.Geral, []),
            new IndeferimentoDoDocumento(true, null, []),
            new RequisitosDoDocumento(ApoioDaAvaliacaoDosDocumentos.Qualquer, null, null, null),
            DadosComprovados: null,
            ExigenciaDeEnvioChave: origem.Chave)).Value!;

    private static RegraDeComprovacao ComumEDoMembro(DocumentoExigido comum, DocumentoExigido doMembro) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.TodosOsItens, null, null), 1, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(comum, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(doMembro, 1, grupoDoFormularioParaRepeticao: Familia).Value!]).Value!;

    private static DefinicaoGrupo FamiliaComMinimo(Obrigatoriedade obrigatoriedade, int minimo) =>
        new(Familia, null, obrigatoriedade, minimo, null, ApoioDaAvaliacaoDosDocumentos.DefinicaoDoGrupoDaFamilia(null).Subitens, incluiCandidato: false);

    private static RegraDeComprovacao UmEntre(params RegraDeComprovacao[] itens) =>
        RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], itens).Value!;

    private static RegraDeComprovacao GrupoRepetidoPorMembro(DocumentoExigido primeiro, DocumentoExigido segundo) =>
        RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(primeiro, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(segundo, 1).Value!], grupoDoFormularioParaRepeticao: Familia).Value!;

    private static RegraDeComprovacao GrupoDeRegrasRepetidasPorMembro(DocumentoExigido primeiro, DocumentoExigido segundo) =>
        RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 1, [], [RegraDeComprovacao.CriarRegraDeDocumento(primeiro, 0, grupoDoFormularioParaRepeticao: Familia).Value!, RegraDeComprovacao.CriarRegraDeDocumento(segundo, 1, grupoDoFormularioParaRepeticao: Familia).Value!]).Value!;

    private static Dictionary<Guid, IReadOnlyList<GrupoDeComprovacao>> GruposPorDocumento(ConfiguracaoAvaliavel configuracao) =>
        Avaliar(configuracao, Respostas()).Documentos.Itens.ToDictionary(static d => d.Documento.Id, static d => d.Grupos);

    [Fact(DisplayName = "A alternativa não enviada de um grupo atendido, inclusive de um grupo externo, é dispensada")]
    public void GrupoCumprido_DispensaAsAlternativasNaoEnviadas()
    {
        DocumentoExigido rg = Geral(), cnh = Geral(), passaporte = Geral();
        RegraDeComprovacao interno = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 1, [], [RegraDeComprovacao.CriarRegraDeDocumento(cnh, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(passaporte, 1).Value!]).Value!;
        RegraDeComprovacao externo = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(rg, 0).Value!, interno]).Value!;

        List<DocumentoAvaliado> comRg = [.. Avaliar(ComRegrasSemGrupo([externo]), Respostas(), apresentacoes: Enviados(rg)).Documentos.Itens];
        List<DocumentoAvaliado> semNada = [.. Avaliar(ComRegrasSemGrupo([externo]), Respostas()).Documentos.Itens];

        comRg.Single(d => d.Documento.Id == rg.Id).DispensadoPeloGrupo.Should().BeFalse("o enviado está atendido, não dispensado");
        comRg.Where(d => d.Documento.Id != rg.Id).Should().OnlyContain(static d => d.DispensadoPeloGrupo, "o RG atende o grupo externo, e a CNH e o passaporte não são necessários");
        semNada.Should().OnlyContain(static d => !d.DispensadoPeloGrupo);
    }

    [Theory(DisplayName = "A alternativa de dois documentos só dispensa a outra com os dois enviados")]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void AlternativaDeDoisDocumentos_SoDispensaCompleta(bool comOsDois, bool dispensa)
    {
        DocumentoExigido cin = Geral(), rg = Geral(), cpf = Geral();
        RegraDeComprovacao rgECpf = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.TodosOsItens, null, null), 1, [], [RegraDeComprovacao.CriarRegraDeDocumento(rg, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(cpf, 1).Value!]).Value!;

        List<DocumentoAvaliado> documentos = [.. Avaliar(ComRegrasSemGrupo([UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(cin, 0).Value!, rgECpf)]),
            Respostas(), apresentacoes: Enviados(comOsDois ? [rg, cpf] : [rg])).Documentos.Itens];

        documentos.Single(d => d.Documento.Id == cin.Id).DispensadoPeloGrupo.Should().Be(dispensa);
        documentos.Where(d => d.Documento.Id != cin.Id).Should().OnlyContain(static d => !d.DispensadoPeloGrupo);
    }

    [Theory(DisplayName = "O grupo que pede dois documentos só dispensa o terceiro depois do segundo, e nunca o documento fora dele")]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void MinimoDeDois_DispensaDepoisDoSegundo(int enviados, bool dispensa)
    {
        DocumentoExigido a = Geral(), b = Geral(), c = Geral(), foraDoGrupo = Geral();
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 0, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(a, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(b, 1).Value!, RegraDeComprovacao.CriarRegraDeDocumento(c, 2).Value!]).Value!;

        List<DocumentoAvaliado> documentos = [.. Avaliar(ComRegrasSemGrupo([grupo, RegraDeComprovacao.CriarRegraDeDocumento(foraDoGrupo, 1).Value!]),
            Respostas(), apresentacoes: Enviados([.. new[] { a, b }.Take(enviados)])).Documentos.Itens];

        documentos.Single(d => d.Documento.Id == c.Id).DispensadoPeloGrupo.Should().Be(dispensa);
        documentos.Single(d => d.Documento.Id == foraDoGrupo.Id).DispensadoPeloGrupo.Should().BeFalse();
    }

    [Fact(DisplayName = "No grupo repetido por membro, o que um membro enviou não dispensa o documento de outro")]
    public void GrupoPorMembro_DispensaSoDoMembroQueAtendeu()
    {
        DocumentoExigido rg = Geral(), cnh = Geral();
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> doPrimeiro = new() { [rg.Id] = [new(Guid.CreateVersion7(), OcorrenciaId: "m1")] };

        List<DocumentoAvaliado> documentos = [.. Avaliar(
            ComRegrasSemGrupo([GrupoRepetidoPorMembro(rg, cnh)]), Respostas(), Membros(("m1", true), ("m2", true)), apresentacoes: doPrimeiro).Documentos.Itens];

        documentos.Should().OnlyContain(static d => !d.DispensaAguardaPessoas, "o que um membro atendeu não depende de quem são os outros");
        documentos.Where(d => d.Documento.Id == cnh.Id).ToDictionary(static d => d.OcorrenciaId!, static d => d.DispensadoPeloGrupo)
            .Should().BeEquivalentTo(new Dictionary<string, bool> { ["m1"] = true, ["m2"] = false });
    }

    [Fact(DisplayName = "O mesmo tipo de documento em dois grupos só é dispensado no grupo atendido")]
    public void MesmoTipoEmDoisGrupos_DispensaSoNoAtendido()
    {
        DocumentoExigido comprovante = Geral(), noAtendido = Geral(), outro = Geral(), noPendente = Geral();

        List<DocumentoAvaliado> documentos = [.. Avaliar(ComRegrasSemGrupo(
            [
                UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(comprovante, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(noAtendido, 1).Value!),
                UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(outro, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(noPendente, 1).Value!),
            ]), Respostas(), apresentacoes: Enviados(comprovante)).Documentos.Itens];

        documentos.Where(static d => d.DispensadoPeloGrupo).Select(static d => d.Documento.Id).Should().Equal(noAtendido.Id);
    }

    [Theory(DisplayName = "A recusa não cita o que um grupo interno já atendido dispensa, e continua quando só ele tinha o obrigatório")]
    [InlineData(true)]
    [InlineData(false)]
    public void Ausentes_NaoCitamODispensado(bool aObrigatorio)
    {
        DocumentoExigido a = aObrigatorio ? Geral() : Facultativo(), b = Facultativo(), c = Geral();
        RegraDeComprovacao interno = UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(b, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(c, 1).Value!);
        RegraDeComprovacao externo = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 0, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(a, 0).Value!, interno]).Value!;

        IReadOnlyList<DocumentoAusente> ausentes = Avaliar(ComRegrasSemGrupo([externo]), Respostas(), apresentacoes: Enviados(b)).Documentos.Ausentes;

        ausentes.Should().ContainSingle().Which.Alternativas.Select(static d => d.Id).Should().Equal(a.Id);
    }

    [Fact(DisplayName = "Enquanto não se sabe quem são os membros, a alternativa que depende deles ainda não dispensa a outra")]
    public void MembrosPorInformar_DispensaAindaNaoVale()
    {
        DocumentoExigido sozinho = Geral(), comum = Geral(), doMembro = Geral();
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(sozinho, 0).Value!, ComumEDoMembro(comum, doMembro))]);
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviados = Enviados(comum);

        DocumentoAvaliado semFamilia = Avaliar(configuracao, Respostas(), apresentacoes: enviados).Documentos.Itens.Single(d => d.Documento.Id == sozinho.Id);
        enviados[doMembro.Id] = [new(Guid.CreateVersion7(), OcorrenciaId: "m1")];
        DocumentoAvaliado comFamilia = Avaliar(configuracao, Respostas(), Membros(("m1", true)), apresentacoes: enviados).Documentos.Itens.Single(d => d.Documento.Id == sozinho.Id);

        (semFamilia.DispensadoPeloGrupo, semFamilia.DispensaAguardaPessoas).Should().Be((true, true), "o envio não muda, e a consulta ainda não dispensa");
        (comFamilia.DispensadoPeloGrupo, comFamilia.DispensaAguardaPessoas).Should().Be((true, false));
        Avaliar(configuracao, Respostas(), apresentacoes: Enviados(sozinho)).Documentos.Itens
            .Single(d => d.Documento.Id == comum.Id).DispensaAguardaPessoas.Should().BeFalse("o documento que não depende dos membros já atende o grupo");
    }

    [Fact(DisplayName = "O documento que recebe o arquivo de outro e está fora do conjunto não vem como dispensado")]
    public void QuemRecebeOArquivo_ForaDoConjunto_NaoEDispensado()
    {
        DocumentoExigido origem = Geral(), alternativa = Geral(), dependente = PeloArquivoDe(origem);
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([RegraDeComprovacao.CriarRegraDeDocumento(origem, 1).Value!,
            UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(alternativa, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(dependente, 1).Value!)]);

        Dictionary<Guid, bool> dispensados = Avaliar(configuracao, Respostas(), apresentacoes: Enviados(alternativa))
            .Documentos.Itens.ToDictionary(static d => d.Documento.Id, static d => d.DispensadoPeloGrupo);

        (dispensados[dependente.Id], dispensados[origem.Id]).Should().Be((true, false));
    }

    [Fact(DisplayName = "Família facultativa informada sem ninguém: a alternativa que depende dela já dispensa a outra")]
    public void FamiliaInformadaVazia_DispensaJaVale()
    {
        DocumentoExigido sozinho = Geral(), comum = Geral(), doMembro = Geral();
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(sozinho, 0).Value!, ComumEDoMembro(comum, doMembro))],
            grupoDaFamilia: FamiliaComMinimo(Obrigatoriedade.Nunca, 0));

        DocumentoAvaliado avaliado = Avaliar(configuracao, Respostas(), Membros(), apresentacoes: Enviados(comum))
            .Documentos.Itens.Single(d => d.Documento.Id == sozinho.Id);

        (avaliado.DispensadoPeloGrupo, avaliado.DispensaAguardaPessoas).Should().Be((true, false));
    }

    [Fact(DisplayName = "Com menos membros do que o mínimo do grupo, o que um membro atendeu já dispensa o outro documento dele")]
    public void ContagemIncompleta_DispensaODoMembroListado()
    {
        DocumentoExigido rg = Geral(), cnh = Geral();
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([GrupoRepetidoPorMembro(rg, cnh)], grupoDaFamilia: FamiliaComMinimo(Obrigatoriedade.Sempre, 2));
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviados = new() { [rg.Id] = [new(Guid.CreateVersion7(), OcorrenciaId: "m1")] };

        DocumentoAvaliado avaliado = Avaliar(configuracao, Respostas(), Membros(("m1", true)), apresentacoes: enviados)
            .Documentos.Itens.Single(d => d.Documento.Id == cnh.Id);

        (avaliado.DispensadoPeloGrupo, avaliado.DispensaAguardaPessoas).Should().Be((true, false));
    }

    [Theory(DisplayName = "O grupo pedido a cada membro só dispensa a alternativa comum quando todos o atenderam")]
    [InlineData(2, true)]
    [InlineData(1, false)]
    public void GrupoPorMembro_DispensaAAlternativaComum(int enviaram, bool dispensa)
    {
        DocumentoExigido comum = Geral(), contracheque = Geral(), declaracao = Geral();
        RegraDeComprovacao porMembro = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 1, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(contracheque, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(declaracao, 1).Value!], grupoDoFormularioParaRepeticao: Familia).Value!;
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviados = new()
        {
            [contracheque.Id] = [.. new[] { "m1", "m2" }.Take(enviaram).Select(static m => new ApresentacaoDocumento(Guid.CreateVersion7(), OcorrenciaId: m))],
        };

        DocumentoAvaliado avaliado = Avaliar(ComRegrasSemGrupo([UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(comum, 0).Value!, porMembro)]),
            Respostas(), Membros(("m1", true), ("m2", true)), apresentacoes: enviados).Documentos.Itens.Single(d => d.Documento.Id == comum.Id);

        (avaliado.DispensadoPeloGrupo, avaliado.DispensaAguardaPessoas).Should().Be((dispensa, false));
    }

    [Fact(DisplayName = "A recusa cita todos os documentos que ainda servem, e nenhum dos dispensados")]
    public void Ausentes_CitamOsQueAindaServem()
    {
        DocumentoExigido a = Geral(), b = Geral(), c = Geral(), d = Geral();
        RegraDeComprovacao externo = RegraDeComprovacao.CriarGrupo(new(FormaDeComprovacao.QuantidadeMinimaDeItens, 2, null), 0, [],
            [RegraDeComprovacao.CriarRegraDeDocumento(a, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(b, 1).Value!,
                UmEntre(RegraDeComprovacao.CriarRegraDeDocumento(c, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(d, 1).Value!)]).Value!;

        IReadOnlyList<DocumentoAusente> ausentes = Avaliar(ComRegrasSemGrupo([externo]), Respostas(), apresentacoes: Enviados(c)).Documentos.Ausentes;

        ausentes.Should().ContainSingle().Which.Alternativas.Select(static x => x.Id).Should().Equal(a.Id, b.Id);
    }

    [Theory(DisplayName = "Por membro, a certidão ou o conjunto de CPF com um entre dois documentos: a recusa cita o que falta daquele membro")]
    [InlineData("", "certidao cin rg cpf")]
    [InlineData("certidao", "")]
    [InlineData("rg cpf", "")]
    [InlineData("cin cpf", "")]
    [InlineData("rg", "certidao cpf")]
    [InlineData("cpf", "certidao cin rg")]
    public void PorMembro_DocumentoOuConjuntoComUmEntreDois(string enviadosPeloSegundo, string citados)
    {
        ArgumentNullException.ThrowIfNull(enviadosPeloSegundo);
        ArgumentNullException.ThrowIfNull(citados);
        Dictionary<string, DocumentoExigido> documentos = new(StringComparer.Ordinal) { ["certidao"] = Geral(), ["cin"] = Geral(), ["rg"] = Geral(), ["cpf"] = Geral() };
        ConfiguracaoAvaliavel configuracao = ComRegrasSemGrupo([CertidaoOuIdentidadeComCpf(documentos)]);
        Dictionary<Guid, IReadOnlyList<ApresentacaoDocumento>> enviados = EnviadosPorDoisMembros(documentos, enviadosPeloSegundo.Split(' '));

        IReadOnlyList<DocumentoAusente> ausentes = Avaliar(configuracao, Respostas(), Membros(("m1", true), ("m2", true)), apresentacoes: enviados).Documentos.Ausentes;

        ausentes.Select(static a => a.OcorrenciaId).Should().Equal(citados.Length == 0 ? [] : ["m2"]);
        ausentes.SelectMany(static a => a.Alternativas).Select(static d => d.Id).Should()
            .Equal(citados.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(nome => documentos[nome].Id));
    }

    [Fact(DisplayName = "O grupo atendido por uma alternativa sem repetição dispensa a alternativa repetida por membro, em cada ocorrência")]
    public void GrupoCumpridoForaDaRepeticao_DispensaAAlternativaRepetida()
    {
        DocumentoExigido cadUnico = Geral(), renda = Geral();
        RegraDeComprovacao grupo = RegraDeComprovacao.CriarGrupo(
            new(FormaDeComprovacao.QuantidadeMinimaDeItens, 1, null), 0, [], [RegraDeComprovacao.CriarRegraDeDocumento(cadUnico, 0).Value!, RegraDeComprovacao.CriarRegraDeDocumento(renda, 1, grupoDoFormularioParaRepeticao: Familia).Value!]).Value!;

        List<DocumentoAvaliado> documentos = [.. Avaliar(
            ComRegrasSemGrupo([grupo]), Respostas(), Membros(("m1", true), ("m2", true)), apresentacoes: Enviados(cadUnico)).Documentos.Itens];

        documentos.Where(d => d.Documento.Id == renda.Id).Should().HaveCount(2).And.OnlyContain(static d => d.DispensadoPeloGrupo);
    }
}
