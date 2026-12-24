-- carmonitdb -> traffic.carmonit 结构迁移（自动生成，勿手改）
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
DROP SCHEMA IF EXISTS "carmonit" CASCADE;
CREATE SCHEMA "carmonit";

CREATE TABLE "carmonit"."base_config_service_area" (
  "fwqbm" varchar(100),
  "fwqmc" varchar(100),
  "lon" varchar(100),
  "lat" varchar(100),
  "road_code" varchar(100),
  "section_code" varchar(100),
  "pile_no" varchar(100)
);
COMMENT ON TABLE "carmonit"."base_config_service_area" IS '服务区';
COMMENT ON COLUMN "carmonit"."base_config_service_area"."fwqbm" IS '判定进入的服务区编码';
COMMENT ON COLUMN "carmonit"."base_config_service_area"."fwqmc" IS '判定进入的服务区名称';
COMMENT ON COLUMN "carmonit"."base_config_service_area"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."base_config_service_area"."lat" IS '维度';
COMMENT ON COLUMN "carmonit"."base_config_service_area"."road_code" IS '路线编码';
COMMENT ON COLUMN "carmonit"."base_config_service_area"."section_code" IS '路段编码';
COMMENT ON COLUMN "carmonit"."base_config_service_area"."pile_no" IS '桩号';

CREATE TABLE "carmonit"."buss_test" (
  "id" varchar(50) NOT NULL,
  "bill_name" varchar(100),
  "bill_type" varchar(10),
  "amount" numeric(19,2),
  "dept_id" bigint,
  "user_id" bigint,
  "apply_time" date,
  "apply_time2" timestamp,
  "file_ids" varchar(500),
  "flow_key" varchar(50),
  "flow_ruid" varchar(50),
  "flow_apply_oid" varchar(50),
  "flow_status" varchar(10) DEFAULT '1',
  "sh_time" timestamp,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."buss_test" IS '业务测试';
COMMENT ON COLUMN "carmonit"."buss_test"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."buss_test"."bill_name" IS '业务名称';
COMMENT ON COLUMN "carmonit"."buss_test"."bill_type" IS '业务名称(字典：1业务2其他)';
COMMENT ON COLUMN "carmonit"."buss_test"."amount" IS '金额';
COMMENT ON COLUMN "carmonit"."buss_test"."dept_id" IS '部门id';
COMMENT ON COLUMN "carmonit"."buss_test"."user_id" IS '人员id';
COMMENT ON COLUMN "carmonit"."buss_test"."apply_time" IS '申请时间';
COMMENT ON COLUMN "carmonit"."buss_test"."apply_time2" IS '时间时分秒';
COMMENT ON COLUMN "carmonit"."buss_test"."file_ids" IS '附件(逗号多个分割)';
COMMENT ON COLUMN "carmonit"."buss_test"."flow_key" IS '流程key';
COMMENT ON COLUMN "carmonit"."buss_test"."flow_ruid" IS '流程实例ID';
COMMENT ON COLUMN "carmonit"."buss_test"."flow_apply_oid" IS '流程申请ID';
COMMENT ON COLUMN "carmonit"."buss_test"."flow_status" IS '流程状态(1起草中2审批中3审批通过4退回修改5审批拒绝)';
COMMENT ON COLUMN "carmonit"."buss_test"."sh_time" IS '审核时间';
COMMENT ON COLUMN "carmonit"."buss_test"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."buss_test"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."buss_test"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."buss_test"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."buss_test"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."buss_test"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."buss_test"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."buss_test"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."buss_test"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."buss_test"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."buss_test"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."buss_test"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_aduit_free" (
  "id" varchar(50) NOT NULL,
  "confirm_id" varchar(50),
  "car_id" varchar(50),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "org_id" varchar(100),
  "org_name" varchar(100),
  "user_ids" text,
  "user_names" text,
  "amount" numeric(19,2),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_aduit_free" IS '补缴处理';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."confirm_id" IS '确认补缴id';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."org_id" IS '处理单位id';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."org_name" IS '处理单位';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."user_ids" IS '录入人员ids';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."user_names" IS '处理人员';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."amount" IS '拆分金额';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_aduit_free"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_confim_free" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "link_name" varchar(50),
  "link_phone" varchar(50),
  "org_id" varchar(100),
  "org_name" varchar(100),
  "user_ids" text,
  "user_names" text,
  "amount" numeric(19,2),
  "aduit_amount" numeric(19,2),
  "except_ids" text NOT NULL,
  "escaped_types" varchar(200),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_confim_free" IS '确认补缴';
COMMENT ON COLUMN "carmonit"."car_confim_free"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_confim_free"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_confim_free"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_confim_free"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_confim_free"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_confim_free"."link_name" IS '司机名称';
COMMENT ON COLUMN "carmonit"."car_confim_free"."link_phone" IS '联系方式';
COMMENT ON COLUMN "carmonit"."car_confim_free"."org_id" IS '录入单位id';
COMMENT ON COLUMN "carmonit"."car_confim_free"."org_name" IS '录入单位';
COMMENT ON COLUMN "carmonit"."car_confim_free"."user_ids" IS '录入人员ids';
COMMENT ON COLUMN "carmonit"."car_confim_free"."user_names" IS '录入人员';
COMMENT ON COLUMN "carmonit"."car_confim_free"."amount" IS '拆分金额';
COMMENT ON COLUMN "carmonit"."car_confim_free"."aduit_amount" IS '处理金额';
COMMENT ON COLUMN "carmonit"."car_confim_free"."except_ids" IS '异常流水ids';
COMMENT ON COLUMN "carmonit"."car_confim_free"."escaped_types" IS '逃费类型s';
COMMENT ON COLUMN "carmonit"."car_confim_free"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_confim_free"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_confim_free"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_confim_free"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_confim_free"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_confim_free"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_confim_free"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_confim_free"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_confim_free"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_confim_free"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_confim_free"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_confim_free"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_except_record" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "pass_type" varchar(100),
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "out_station_id" varchar(100),
  "out_station" varchar(100),
  "out_time" timestamp,
  "total_amount" numeric(19,2),
  "charge_amount" numeric(19,2),
  "dif_amount" numeric(19,2),
  "escaped_type" varchar(50),
  "confirm_id" varchar(50),
  "remark" varchar(1000),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_except_record" IS '异常车辆流水';
COMMENT ON COLUMN "carmonit"."car_except_record"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_except_record"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_except_record"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_except_record"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_except_record"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_except_record"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."car_except_record"."pass_type" IS '通行标识（1人工2ETC）';
COMMENT ON COLUMN "carmonit"."car_except_record"."in_station_id" IS '入口站id';
COMMENT ON COLUMN "carmonit"."car_except_record"."in_station" IS '入口站';
COMMENT ON COLUMN "carmonit"."car_except_record"."in_time" IS '入口时间';
COMMENT ON COLUMN "carmonit"."car_except_record"."out_station_id" IS '出口站id';
COMMENT ON COLUMN "carmonit"."car_except_record"."out_station" IS '出口站';
COMMENT ON COLUMN "carmonit"."car_except_record"."out_time" IS '出口时间';
COMMENT ON COLUMN "carmonit"."car_except_record"."total_amount" IS '应缴金额';
COMMENT ON COLUMN "carmonit"."car_except_record"."charge_amount" IS '收费金额';
COMMENT ON COLUMN "carmonit"."car_except_record"."dif_amount" IS '差额';
COMMENT ON COLUMN "carmonit"."car_except_record"."escaped_type" IS '逃费类型（字典：1少轴2屏蔽3货车客标4有入无出5绿通换挂）';
COMMENT ON COLUMN "carmonit"."car_except_record"."confirm_id" IS '确认补缴id';
COMMENT ON COLUMN "carmonit"."car_except_record"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_except_record"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_except_record"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_except_record"."status" IS '状态（0未补交1.部分补缴2全部补交）';
COMMENT ON COLUMN "carmonit"."car_except_record"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_except_record"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_except_record"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_except_record"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_except_record"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_except_record"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_except_record"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_except_record"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_fee_record" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "out_station_id" varchar(100),
  "out_station" varchar(100),
  "out_time" timestamp,
  "charge_type" varchar(10),
  "amount" numeric(19,2),
  "except_id" varchar(50) NOT NULL,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_fee_record" IS '收费流水';
COMMENT ON COLUMN "carmonit"."car_fee_record"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_fee_record"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_fee_record"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_fee_record"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_fee_record"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_fee_record"."in_station_id" IS '入口站id';
COMMENT ON COLUMN "carmonit"."car_fee_record"."in_station" IS '入口站';
COMMENT ON COLUMN "carmonit"."car_fee_record"."in_time" IS '入口时间';
COMMENT ON COLUMN "carmonit"."car_fee_record"."out_station_id" IS '出口站id';
COMMENT ON COLUMN "carmonit"."car_fee_record"."out_station" IS '出口站';
COMMENT ON COLUMN "carmonit"."car_fee_record"."out_time" IS '出口时间';
COMMENT ON COLUMN "carmonit"."car_fee_record"."charge_type" IS '交易类型（字典：1出口交易2逃费补缴）';
COMMENT ON COLUMN "carmonit"."car_fee_record"."amount" IS '收费金额';
COMMENT ON COLUMN "carmonit"."car_fee_record"."except_id" IS '异常流水id';
COMMENT ON COLUMN "carmonit"."car_fee_record"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_fee_record"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_fee_record"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_fee_record"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_fee_record"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_fee_record"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_fee_record"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_fee_record"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_fee_record"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_fee_record"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_fee_record"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_fee_record"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_info" (
  "id" varchar(50) NOT NULL,
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "escaped_type" varchar(50),
  "escaped_type_name" varchar(200),
  "escaped_amount" numeric(19,2),
  "escaped_num" integer,
  "return_amount" numeric(19,2),
  "total_amount" numeric(19,2),
  "charge_amount" numeric(19,2),
  "dif_amount" numeric(19,2),
  "auit_org_id" varchar(1000),
  "auit_org_name" varchar(1000),
  "is_white" varchar(10) DEFAULT '0',
  "white_remark" varchar(500),
  "file_ids" varchar(500),
  "brand" varchar(100),
  "plate_color" varchar(10),
  "plate_type" varchar(100),
  "car_color" varchar(100),
  "data_source" varchar(10),
  "data_source_name" varchar(100),
  "last_pass_time" timestamp,
  "last_pass_picture" varchar(500),
  "last_pass_type" varchar(100),
  "last_pass_address" varchar(100),
  "last_pass_longitude" varchar(100),
  "last_pass_latitude" varchar(100),
  "last_pass_cardirection" varchar(100),
  "road_section_id" varchar(100),
  "section_code" varchar(128),
  "road_section_name" varchar(100),
  "next_pass_time" timestamp,
  "next_pass_type" varchar(100),
  "next_pass_address" varchar(100),
  "next_pass_longitude" varchar(100),
  "next_pass_latitude" varchar(100),
  "track_id" varchar(100),
  "track_josn" text,
  "org_id" varchar(100),
  "org_code" varchar(128),
  "org_name" varchar(100),
  "gantry_code" text,
  "road_code" varchar(128),
  "road_name" varchar(128),
  "toll_code" varchar(128),
  "toll_name" varchar(128),
  "link_name" varchar(50),
  "link_phone" varchar(50),
  "fwqbm" varchar(255),
  "fwqmc" varchar(255),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_info" IS '车辆信息';
COMMENT ON COLUMN "carmonit"."car_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_info"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_info"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_info"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_info"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."car_info"."escaped_type" IS '逃费类型（字典：1少轴2屏蔽3货车客标4有入无出5绿通换挂）';
COMMENT ON COLUMN "carmonit"."car_info"."escaped_type_name" IS '逃费类型名称';
COMMENT ON COLUMN "carmonit"."car_info"."escaped_amount" IS '逃费金额（元）';
COMMENT ON COLUMN "carmonit"."car_info"."escaped_num" IS '逃费次数(反改)';
COMMENT ON COLUMN "carmonit"."car_info"."return_amount" IS '累计追缴金额（元）';
COMMENT ON COLUMN "carmonit"."car_info"."total_amount" IS '应缴金额';
COMMENT ON COLUMN "carmonit"."car_info"."charge_amount" IS '收费金额';
COMMENT ON COLUMN "carmonit"."car_info"."dif_amount" IS '差额';
COMMENT ON COLUMN "carmonit"."car_info"."auit_org_id" IS '处理单位id';
COMMENT ON COLUMN "carmonit"."car_info"."auit_org_name" IS '处理单位';
COMMENT ON COLUMN "carmonit"."car_info"."is_white" IS '是否在白名单（0否1是）';
COMMENT ON COLUMN "carmonit"."car_info"."white_remark" IS '白名单原因';
COMMENT ON COLUMN "carmonit"."car_info"."file_ids" IS '图片(附件ids)';
COMMENT ON COLUMN "carmonit"."car_info"."brand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."car_info"."plate_color" IS '车牌颜色（字典：1白色2黑色）';
COMMENT ON COLUMN "carmonit"."car_info"."plate_type" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."car_info"."car_color" IS '车辆颜色（字典：1白色2黑色）';
COMMENT ON COLUMN "carmonit"."car_info"."data_source" IS '数据来源(1?架抓拍2收费站抓拍)3服务区抓拍)4省界抓拍)';
COMMENT ON COLUMN "carmonit"."car_info"."data_source_name" IS '来源名称';
COMMENT ON COLUMN "carmonit"."car_info"."last_pass_time" IS '最后通行时间';
COMMENT ON COLUMN "carmonit"."car_info"."last_pass_picture" IS '最后通行图片';
COMMENT ON COLUMN "carmonit"."car_info"."last_pass_type" IS '最后通行类型(1?架2收费拍)3服务区)';
COMMENT ON COLUMN "carmonit"."car_info"."last_pass_address" IS '最后通行地址';
COMMENT ON COLUMN "carmonit"."car_info"."last_pass_longitude" IS '最后通行经度';
COMMENT ON COLUMN "carmonit"."car_info"."last_pass_latitude" IS '最后通行维度';
COMMENT ON COLUMN "carmonit"."car_info"."last_pass_cardirection" IS '驾驶(1上行2下行3未知)';
COMMENT ON COLUMN "carmonit"."car_info"."road_section_id" IS '管理中心路段id';
COMMENT ON COLUMN "carmonit"."car_info"."section_code" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."car_info"."road_section_name" IS '管理中心路段名称';
COMMENT ON COLUMN "carmonit"."car_info"."next_pass_time" IS '预计下一个通行时间';
COMMENT ON COLUMN "carmonit"."car_info"."next_pass_type" IS '预计下一个通行类型';
COMMENT ON COLUMN "carmonit"."car_info"."next_pass_address" IS '预计下一个通行地址';
COMMENT ON COLUMN "carmonit"."car_info"."next_pass_longitude" IS '预计下一个通行经度';
COMMENT ON COLUMN "carmonit"."car_info"."next_pass_latitude" IS '预计下一个通行维度';
COMMENT ON COLUMN "carmonit"."car_info"."track_id" IS '行驶轨迹id';
COMMENT ON COLUMN "carmonit"."car_info"."track_josn" IS '行驶轨迹josn';
COMMENT ON COLUMN "carmonit"."car_info"."org_id" IS '管理中心id';
COMMENT ON COLUMN "carmonit"."car_info"."org_code" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."car_info"."org_name" IS '管理中心名称';
COMMENT ON COLUMN "carmonit"."car_info"."gantry_code" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."car_info"."road_code" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."car_info"."road_name" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."car_info"."toll_code" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."car_info"."toll_name" IS '所属收费站名称';
COMMENT ON COLUMN "carmonit"."car_info"."link_name" IS '司机名称';
COMMENT ON COLUMN "carmonit"."car_info"."link_phone" IS '联系方式';
COMMENT ON COLUMN "carmonit"."car_info"."fwqbm" IS '服务区编码';
COMMENT ON COLUMN "carmonit"."car_info"."fwqmc" IS '服务区名称';
COMMENT ON COLUMN "carmonit"."car_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_info"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_info"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_info"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_info"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_query_log" (
  "id" varchar(50) NOT NULL,
  "user_id" varchar(100),
  "user_name" varchar(100),
  "user_ip" varchar(100),
  "model_type" varchar(10),
  "menu_point" varchar(10),
  "query_condition" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_query_log" IS '车辆查询日志';
COMMENT ON COLUMN "carmonit"."car_query_log"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_query_log"."user_id" IS '用户ID';
COMMENT ON COLUMN "carmonit"."car_query_log"."user_name" IS '用户名称';
COMMENT ON COLUMN "carmonit"."car_query_log"."user_ip" IS '用户IP';
COMMENT ON COLUMN "carmonit"."car_query_log"."model_type" IS '模块菜单(1轨迹单2门架拍识3门架交易流水)';
COMMENT ON COLUMN "carmonit"."car_query_log"."menu_point" IS '模块功能(1查看2导出)';
COMMENT ON COLUMN "carmonit"."car_query_log"."query_condition" IS '查询条件';
COMMENT ON COLUMN "carmonit"."car_query_log"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_query_log"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_query_log"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_query_log"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_query_log"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_query_log"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_query_log"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_query_log"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_query_log"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_query_log"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_query_log"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_query_log"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_route_detail" (
  "id" varchar(50) NOT NULL,
  "route_id" varchar(50),
  "car_id" varchar(50),
  "car_no" varchar(100),
  "data_source" varchar(10),
  "data_source_name" varchar(100),
  "last_pass_time" timestamp,
  "last_pass_picture" varchar(500),
  "last_pass_type" varchar(100),
  "last_pass_address" varchar(100),
  "last_pass_longitude" varchar(100),
  "last_pass_latitude" varchar(100),
  "last_pass_cardirection" varchar(100),
  "road_section_id" varchar(100),
  "road_section_name" varchar(100),
  "next_pass_time" timestamp,
  "next_pass_type" varchar(100),
  "next_pass_address" varchar(100),
  "next_pass_longitude" varchar(100),
  "next_pass_latitude" varchar(100),
  "org_id" varchar(100),
  "org_name" varchar(100),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_route_detail" IS '常用路线明细';
COMMENT ON COLUMN "carmonit"."car_route_detail"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_route_detail"."route_id" IS '路线d';
COMMENT ON COLUMN "carmonit"."car_route_detail"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_route_detail"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_route_detail"."data_source" IS '数据来源(1?架抓拍2收费站抓拍)3服务区抓拍)4省界抓拍)';
COMMENT ON COLUMN "carmonit"."car_route_detail"."data_source_name" IS '来源名称';
COMMENT ON COLUMN "carmonit"."car_route_detail"."last_pass_time" IS '最后通行时间';
COMMENT ON COLUMN "carmonit"."car_route_detail"."last_pass_picture" IS '最后通行图片';
COMMENT ON COLUMN "carmonit"."car_route_detail"."last_pass_type" IS '最后通行类型(1?架2收费拍)3服务区)';
COMMENT ON COLUMN "carmonit"."car_route_detail"."last_pass_address" IS '最后通行地址';
COMMENT ON COLUMN "carmonit"."car_route_detail"."last_pass_longitude" IS '最后通行经度';
COMMENT ON COLUMN "carmonit"."car_route_detail"."last_pass_latitude" IS '最后通行维度';
COMMENT ON COLUMN "carmonit"."car_route_detail"."last_pass_cardirection" IS '驾驶(1上行2下行3未知)';
COMMENT ON COLUMN "carmonit"."car_route_detail"."road_section_id" IS '管理中心路段id';
COMMENT ON COLUMN "carmonit"."car_route_detail"."road_section_name" IS '管理中心路段名称';
COMMENT ON COLUMN "carmonit"."car_route_detail"."next_pass_time" IS '预计下一个通行时间';
COMMENT ON COLUMN "carmonit"."car_route_detail"."next_pass_type" IS '预计下一个通行类型';
COMMENT ON COLUMN "carmonit"."car_route_detail"."next_pass_address" IS '预计下一个通行地址';
COMMENT ON COLUMN "carmonit"."car_route_detail"."next_pass_longitude" IS '预计下一个通行经度';
COMMENT ON COLUMN "carmonit"."car_route_detail"."next_pass_latitude" IS '预计下一个通行维度';
COMMENT ON COLUMN "carmonit"."car_route_detail"."org_id" IS '管理中心id';
COMMENT ON COLUMN "carmonit"."car_route_detail"."org_name" IS '管理中心名称';
COMMENT ON COLUMN "carmonit"."car_route_detail"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_route_detail"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_route_detail"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_route_detail"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_route_detail"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_route_detail"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_route_detail"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_route_detail"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_route_detail"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_route_detail"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_route_detail"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_route_detail"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_route_info" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50) NOT NULL,
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "start_address" varchar(100),
  "start_longitude" varchar(100),
  "start_latitude" varchar(100),
  "end_address" varchar(100),
  "end_longitude" varchar(100),
  "end_latitude" varchar(100),
  "route_detail" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_route_info" IS '常用路线';
COMMENT ON COLUMN "carmonit"."car_route_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_route_info"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_route_info"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_route_info"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_route_info"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_route_info"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."car_route_info"."start_address" IS '起点通行地址';
COMMENT ON COLUMN "carmonit"."car_route_info"."start_longitude" IS '最后通行经度';
COMMENT ON COLUMN "carmonit"."car_route_info"."start_latitude" IS '起点通行维度';
COMMENT ON COLUMN "carmonit"."car_route_info"."end_address" IS '终点通行地址';
COMMENT ON COLUMN "carmonit"."car_route_info"."end_longitude" IS '终点通行经度';
COMMENT ON COLUMN "carmonit"."car_route_info"."end_latitude" IS '终点通行维度';
COMMENT ON COLUMN "carmonit"."car_route_info"."route_detail" IS '路线明细JOSN';
COMMENT ON COLUMN "carmonit"."car_route_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_route_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_route_info"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_route_info"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_route_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_route_info"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_route_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_route_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_route_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_route_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_route_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_route_info"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_split_record" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "pass_type" varchar(100),
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "out_station_id" varchar(100),
  "out_station" varchar(100),
  "out_time" timestamp,
  "amount" numeric(19,2),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_split_record" IS '拆分流水';
COMMENT ON COLUMN "carmonit"."car_split_record"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_split_record"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_split_record"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_split_record"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_split_record"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_split_record"."pass_type" IS '通信标识（1人工2ETC）';
COMMENT ON COLUMN "carmonit"."car_split_record"."in_station_id" IS '入口站id';
COMMENT ON COLUMN "carmonit"."car_split_record"."in_station" IS '入口站';
COMMENT ON COLUMN "carmonit"."car_split_record"."in_time" IS '入口时间';
COMMENT ON COLUMN "carmonit"."car_split_record"."out_station_id" IS '出口站id';
COMMENT ON COLUMN "carmonit"."car_split_record"."out_station" IS '出口站';
COMMENT ON COLUMN "carmonit"."car_split_record"."out_time" IS '出口时间';
COMMENT ON COLUMN "carmonit"."car_split_record"."amount" IS '拆分金额';
COMMENT ON COLUMN "carmonit"."car_split_record"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_split_record"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_split_record"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_split_record"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_split_record"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_split_record"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_split_record"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_split_record"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_split_record"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_split_record"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_split_record"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_suspicious" (
  "id" varchar(50) NOT NULL,
  "plate_color" varchar(10),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "pass_type" varchar(100),
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "out_station_id" varchar(100),
  "out_station" varchar(100),
  "out_time" timestamp,
  "gantry_station_id" varchar(100),
  "gantryt_station" varchar(100),
  "gantry_time" timestamp,
  "file_ids" varchar(500),
  "out_gantry_station_id" varchar(100),
  "out_gantryt_station" varchar(100),
  "out_gantry_time" timestamp,
  "out_file_ids" varchar(500),
  "escaped_type" varchar(50),
  "escaped_type_name" varchar(200),
  "escaped_num" integer,
  "is_except" char(1) DEFAULT '0',
  "except_remark" varchar(500),
  "except_file_ids" varchar(500),
  "check_status" varchar(10) DEFAULT '0',
  "org_id" varchar(100),
  "org_name" varchar(100),
  "is_white" varchar(10) DEFAULT '0',
  "white_remark" varchar(500),
  "white_file_ids" varchar(500),
  "road_code" varchar(128),
  "road_name" varchar(128),
  "section_code" varchar(128),
  "section_name" varchar(128),
  "track_id" varchar(100),
  "track_josn" text,
  "track_names" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_suspicious" IS '可疑车辆';
COMMENT ON COLUMN "carmonit"."car_suspicious"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_suspicious"."plate_color" IS '车牌颜色（字典：1白色2黑色）';
COMMENT ON COLUMN "carmonit"."car_suspicious"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_suspicious"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_suspicious"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_suspicious"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."car_suspicious"."pass_type" IS '通行标识（1人工2ETC）';
COMMENT ON COLUMN "carmonit"."car_suspicious"."in_station_id" IS '入口站id';
COMMENT ON COLUMN "carmonit"."car_suspicious"."in_station" IS '入口站';
COMMENT ON COLUMN "carmonit"."car_suspicious"."in_time" IS '通行时间';
COMMENT ON COLUMN "carmonit"."car_suspicious"."out_station_id" IS '出口站id';
COMMENT ON COLUMN "carmonit"."car_suspicious"."out_station" IS '出口站';
COMMENT ON COLUMN "carmonit"."car_suspicious"."out_time" IS '出口时间';
COMMENT ON COLUMN "carmonit"."car_suspicious"."gantry_station_id" IS '门架id';
COMMENT ON COLUMN "carmonit"."car_suspicious"."gantryt_station" IS '门架名称';
COMMENT ON COLUMN "carmonit"."car_suspicious"."gantry_time" IS '经过时间';
COMMENT ON COLUMN "carmonit"."car_suspicious"."file_ids" IS '图片(附件ids)';
COMMENT ON COLUMN "carmonit"."car_suspicious"."out_gantry_station_id" IS '终止门架id';
COMMENT ON COLUMN "carmonit"."car_suspicious"."out_gantryt_station" IS '终止门架名称';
COMMENT ON COLUMN "carmonit"."car_suspicious"."out_gantry_time" IS '终止经过时间';
COMMENT ON COLUMN "carmonit"."car_suspicious"."out_file_ids" IS '终止图片(附件ids)';
COMMENT ON COLUMN "carmonit"."car_suspicious"."escaped_type" IS '逃费类型（字典：1少轴2屏蔽3货车客标4有入无出5绿通换挂）';
COMMENT ON COLUMN "carmonit"."car_suspicious"."escaped_type_name" IS '逃费类型名称';
COMMENT ON COLUMN "carmonit"."car_suspicious"."escaped_num" IS '异常通行门架次数';
COMMENT ON COLUMN "carmonit"."car_suspicious"."is_except" IS '是否为可疑车辆';
COMMENT ON COLUMN "carmonit"."car_suspicious"."except_remark" IS '可疑原因';
COMMENT ON COLUMN "carmonit"."car_suspicious"."except_file_ids" IS '可疑材料';
COMMENT ON COLUMN "carmonit"."car_suspicious"."check_status" IS '核实状态（0未核实1已核实）';
COMMENT ON COLUMN "carmonit"."car_suspicious"."org_id" IS '管理中心id';
COMMENT ON COLUMN "carmonit"."car_suspicious"."org_name" IS '管理中心名称';
COMMENT ON COLUMN "carmonit"."car_suspicious"."is_white" IS '是否在白名单（0否1是）';
COMMENT ON COLUMN "carmonit"."car_suspicious"."white_remark" IS '白名单原因';
COMMENT ON COLUMN "carmonit"."car_suspicious"."white_file_ids" IS '白名单材料';
COMMENT ON COLUMN "carmonit"."car_suspicious"."road_code" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."car_suspicious"."road_name" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."car_suspicious"."section_code" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."car_suspicious"."section_name" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."car_suspicious"."track_id" IS '行驶轨迹id';
COMMENT ON COLUMN "carmonit"."car_suspicious"."track_josn" IS '行驶轨迹josn';
COMMENT ON COLUMN "carmonit"."car_suspicious"."track_names" IS '轨迹点集合';
COMMENT ON COLUMN "carmonit"."car_suspicious"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_suspicious"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_suspicious"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_suspicious"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_suspicious"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_suspicious"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_suspicious"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_suspicious"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_suspicious"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_suspicious"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_suspicious"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_suspicious"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_suspicious_back" (
  "id" varchar(50) NOT NULL,
  "plate_color" varchar(10),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "pass_type" varchar(100),
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "out_station_id" varchar(100),
  "out_station" varchar(100),
  "out_time" timestamp,
  "gantry_station_id" varchar(100),
  "gantryt_station" varchar(100),
  "gantry_time" timestamp,
  "file_ids" varchar(500),
  "out_gantry_station_id" varchar(100),
  "out_gantryt_station" varchar(100),
  "out_gantry_time" timestamp,
  "out_file_ids" varchar(500),
  "escaped_type" varchar(50),
  "escaped_type_name" varchar(200),
  "escaped_num" integer,
  "is_except" char(1) DEFAULT '0',
  "except_remark" varchar(500),
  "except_file_ids" varchar(500),
  "check_status" varchar(10) DEFAULT '0',
  "org_id" varchar(100),
  "org_name" varchar(100),
  "is_white" varchar(10) DEFAULT '0',
  "white_remark" varchar(500),
  "white_file_ids" varchar(500),
  "road_code" varchar(128),
  "road_name" varchar(128),
  "section_code" varchar(128),
  "section_name" varchar(128),
  "track_id" varchar(100),
  "track_josn" text,
  "track_names" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_suspicious_back" IS '可疑车辆';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."plate_color" IS '车牌颜色（字典：1白色2黑色）';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."pass_type" IS '通行标识（1人工2ETC）';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."in_station_id" IS '入口站id';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."in_station" IS '入口站';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."in_time" IS '通行时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."out_station_id" IS '出口站id';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."out_station" IS '出口站';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."out_time" IS '出口时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."gantry_station_id" IS '门架id';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."gantryt_station" IS '门架名称';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."gantry_time" IS '经过时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."file_ids" IS '图片(附件ids)';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."out_gantry_station_id" IS '终止门架id';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."out_gantryt_station" IS '终止门架名称';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."out_gantry_time" IS '终止经过时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."out_file_ids" IS '终止图片(附件ids)';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."escaped_type" IS '逃费类型（字典：1少轴2屏蔽3货车客标4有入无出5绿通换挂）';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."escaped_type_name" IS '逃费类型名称';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."escaped_num" IS '异常通行门架次数';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."is_except" IS '是否为可疑车辆';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."except_remark" IS '可疑原因';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."except_file_ids" IS '可疑材料';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."check_status" IS '核实状态（0未核实1已核实）';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."org_id" IS '管理中心id';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."org_name" IS '管理中心名称';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."is_white" IS '是否在白名单（0否1是）';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."white_remark" IS '白名单原因';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."white_file_ids" IS '白名单材料';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."road_code" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."road_name" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."section_code" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."section_name" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."track_id" IS '行驶轨迹id';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."track_josn" IS '行驶轨迹josn';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."track_names" IS '轨迹点集合';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_back"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_suspicious_check" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50),
  "car_no" varchar(100),
  "suspicous_flag" char(1),
  "escaped_type" varchar(50),
  "charge_amount" numeric(19,2),
  "total_amount" numeric(19,2),
  "dif_amount" numeric(19,2),
  "attachments" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_suspicious_check" IS '可疑车辆人工核实';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."suspicous_flag" IS '是否为可疑车辆';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."escaped_type" IS '逃费类型（字典：1少轴2屏蔽3货车客标4有入无出5绿通换挂）';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."charge_amount" IS '收费金额';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."total_amount" IS '应缴金额';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."dif_amount" IS '差额';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."attachments" IS '附件';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_suspicious_check"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_track_info" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50),
  "car_no" varchar(100),
  "longitude" varchar(100),
  "latitude" varchar(100),
  "device_type" varchar(100),
  "device_no" varchar(100),
  "lane_no" varchar(100),
  "snap_time" timestamp,
  "receive_time" timestamp,
  "snap_pic" text,
  "road_section_id" varchar(100),
  "road_section_name" varchar(100),
  "track_id" varchar(100),
  "track_josn" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_track_info" IS '车辆行驶轨迹';
COMMENT ON COLUMN "carmonit"."car_track_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_track_info"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_track_info"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_track_info"."longitude" IS '经度';
COMMENT ON COLUMN "carmonit"."car_track_info"."latitude" IS '维度';
COMMENT ON COLUMN "carmonit"."car_track_info"."device_type" IS '设备类型';
COMMENT ON COLUMN "carmonit"."car_track_info"."device_no" IS '设备编号';
COMMENT ON COLUMN "carmonit"."car_track_info"."lane_no" IS '车道编号';
COMMENT ON COLUMN "carmonit"."car_track_info"."snap_time" IS '抓拍时间';
COMMENT ON COLUMN "carmonit"."car_track_info"."receive_time" IS '接收时间';
COMMENT ON COLUMN "carmonit"."car_track_info"."snap_pic" IS '抓拍图片';
COMMENT ON COLUMN "carmonit"."car_track_info"."road_section_id" IS '管理中心路段id';
COMMENT ON COLUMN "carmonit"."car_track_info"."road_section_name" IS '管理中心路段名称';
COMMENT ON COLUMN "carmonit"."car_track_info"."track_id" IS '行驶轨迹id';
COMMENT ON COLUMN "carmonit"."car_track_info"."track_josn" IS '行驶轨迹josn';
COMMENT ON COLUMN "carmonit"."car_track_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_track_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_track_info"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_track_info"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_track_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_track_info"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_track_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_track_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_track_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_track_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_track_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_track_info"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_warning_config" (
  "id" varchar(50) NOT NULL,
  "gantry_code_in" varchar(50),
  "gantry_name_in" varchar(50),
  "gantry_code_out" varchar(50),
  "gantry_name_out" varchar(50),
  "time_span" integer,
  "fwqbm" varchar(100),
  "fwqmc" varchar(100),
  "lon" varchar(100),
  "lat" varchar(100),
  "road_code" varchar(100),
  "section_code" varchar(100),
  "pile_no" varchar(100),
  "remark" varchar(500),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_warning_config" IS '服务区判定规则';
COMMENT ON COLUMN "carmonit"."car_warning_config"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_warning_config"."gantry_code_in" IS '进入门架编号（分离）';
COMMENT ON COLUMN "carmonit"."car_warning_config"."gantry_name_in" IS '进入门架名称';
COMMENT ON COLUMN "carmonit"."car_warning_config"."gantry_code_out" IS '出去门架编号（分离）';
COMMENT ON COLUMN "carmonit"."car_warning_config"."gantry_name_out" IS '出去门架名称';
COMMENT ON COLUMN "carmonit"."car_warning_config"."time_span" IS '判定时间间隔（分钟）';
COMMENT ON COLUMN "carmonit"."car_warning_config"."fwqbm" IS '判定进入的服务区编码';
COMMENT ON COLUMN "carmonit"."car_warning_config"."fwqmc" IS '判定进入的服务区名称';
COMMENT ON COLUMN "carmonit"."car_warning_config"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."car_warning_config"."lat" IS '维度';
COMMENT ON COLUMN "carmonit"."car_warning_config"."road_code" IS '路线编码';
COMMENT ON COLUMN "carmonit"."car_warning_config"."section_code" IS '路段编码';
COMMENT ON COLUMN "carmonit"."car_warning_config"."pile_no" IS '桩号';
COMMENT ON COLUMN "carmonit"."car_warning_config"."remark" IS '备注';

CREATE TABLE "carmonit"."car_warning_info" (
  "id" varchar(50) NOT NULL,
  "car_id" varchar(50),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "gantry_station_id" varchar(100),
  "gantryt_station" varchar(100),
  "gantry_time" timestamp,
  "file_ids" varchar(500),
  "next_pass_time" timestamp,
  "next_pass_type" varchar(100),
  "next_pass_address" varchar(100),
  "next_pass_longitude" varchar(100),
  "next_pass_latitude" varchar(100),
  "road_code" varchar(128),
  "road_name" varchar(128),
  "section_code" varchar(128),
  "section_name" varchar(128),
  "track_id" varchar(100),
  "track_josn" text,
  "track_names" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_warning_info" IS '预警车辆';
COMMENT ON COLUMN "carmonit"."car_warning_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_warning_info"."car_id" IS '车辆id';
COMMENT ON COLUMN "carmonit"."car_warning_info"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_warning_info"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_warning_info"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_warning_info"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."car_warning_info"."in_station_id" IS '入口站id';
COMMENT ON COLUMN "carmonit"."car_warning_info"."in_station" IS '入口站';
COMMENT ON COLUMN "carmonit"."car_warning_info"."in_time" IS '入口时间';
COMMENT ON COLUMN "carmonit"."car_warning_info"."gantry_station_id" IS '门架id';
COMMENT ON COLUMN "carmonit"."car_warning_info"."gantryt_station" IS '门架名称';
COMMENT ON COLUMN "carmonit"."car_warning_info"."gantry_time" IS '经过时间';
COMMENT ON COLUMN "carmonit"."car_warning_info"."file_ids" IS '图片(附件ids)';
COMMENT ON COLUMN "carmonit"."car_warning_info"."next_pass_time" IS '预计下一个通行时间';
COMMENT ON COLUMN "carmonit"."car_warning_info"."next_pass_type" IS '预计下一个通行类型';
COMMENT ON COLUMN "carmonit"."car_warning_info"."next_pass_address" IS '预计下一个通行地址';
COMMENT ON COLUMN "carmonit"."car_warning_info"."next_pass_longitude" IS '预计下一个通行经度';
COMMENT ON COLUMN "carmonit"."car_warning_info"."next_pass_latitude" IS '预计下一个通行维度';
COMMENT ON COLUMN "carmonit"."car_warning_info"."road_code" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."car_warning_info"."road_name" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."car_warning_info"."section_code" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."car_warning_info"."section_name" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."car_warning_info"."track_id" IS '行驶轨迹id';
COMMENT ON COLUMN "carmonit"."car_warning_info"."track_josn" IS '行驶轨迹josn';
COMMENT ON COLUMN "carmonit"."car_warning_info"."track_names" IS '轨迹点集合';
COMMENT ON COLUMN "carmonit"."car_warning_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_warning_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_warning_info"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_warning_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_warning_info"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_warning_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_warning_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_warning_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_warning_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_warning_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_warning_info"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_warning_rule" (
  "id" varchar(50) NOT NULL,
  "rule_name" varchar(100),
  "notice_range_id" text,
  "notice_range_anme" text,
  "notice" varchar(500),
  "notice_type" varchar(10),
  "notice_user_id" text,
  "notice_user_name" text,
  "org_id" text,
  "org_name" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_warning_rule" IS '预警规则';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."rule_name" IS '规则名称';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."notice_range_id" IS '预警范围id(包含的路段范围)';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."notice_range_anme" IS '预警范围(包含的路段范围)';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."notice" IS '通知';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."notice_type" IS '通知方式';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."notice_user_id" IS '通知人员id';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."notice_user_name" IS '通知人员';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."org_id" IS '所属站/所';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."org_name" IS '所属站/所';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_warning_rule"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."car_white_info" (
  "id" varchar(50) NOT NULL,
  "plate_color" varchar(10),
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "file_ids" varchar(500),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."car_white_info" IS '车俩白名单';
COMMENT ON COLUMN "carmonit"."car_white_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."car_white_info"."plate_color" IS '车牌颜色（字典：1白色2黑色）';
COMMENT ON COLUMN "carmonit"."car_white_info"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."car_white_info"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."car_white_info"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."car_white_info"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."car_white_info"."file_ids" IS '相关附件(附件ids)';
COMMENT ON COLUMN "carmonit"."car_white_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."car_white_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."car_white_info"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."car_white_info"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."car_white_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."car_white_info"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."car_white_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."car_white_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."car_white_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."car_white_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."car_white_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."car_white_info"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."dwd_lczt_fwqjcxx" (
  "agent_pk" varchar(255),
  "yxtzj" varchar(255),
  "fwqbm" varchar(255),
  "fwqmc" varchar(255),
  "fxdm" varchar(255),
  "fxmc" varchar(255),
  "jd" varchar(255),
  "wd" varchar(255),
  "sslxbh" varchar(255),
  "sslxmc" varchar(255),
  "ssldbh" varchar(255),
  "ssldmc" varchar(255),
  "sczhkgs" varchar(255),
  "sczhszgs" varchar(255),
  "mj" varchar(255),
  "synx" varchar(255),
  "xzqhdm" varchar(255),
  "xzqhmc" varchar(255),
  "ssglzxbm" varchar(255),
  "ssglzxmc" varchar(255),
  "yyrq" varchar(255),
  "cws" varchar(255),
  "sfszlkk" varchar(255),
  "cdzs" varchar(255),
  "sfcyfw" varchar(255),
  "sftgzsfw" varchar(255),
  "sftgqxfw" varchar(255),
  "sftgcsfw" varchar(255),
  "sftgjyfw" varchar(255),
  "sftgcshfw" varchar(255),
  "lyxt" varchar(255),
  "load_time" varchar(255),
  "all_col_pk" varchar(255)
);
COMMENT ON TABLE "carmonit"."dwd_lczt_fwqjcxx" IS '服务区基础信息';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."agent_pk" IS '代理主键';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."yxtzj" IS '源系统主键';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."fwqbm" IS '服务区编码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."fwqmc" IS '服务区名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."fxdm" IS '方向代码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."fxmc" IS '方向名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."jd" IS '经度';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."wd" IS '纬度';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sslxbh" IS '所属路线编号';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sslxmc" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."ssldbh" IS '所属路段编号';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."ssldmc" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sczhkgs" IS '所处桩号(K格式)';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sczhszgs" IS '所处桩号(数值格式)';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."mj" IS '面积(平方米)';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."synx" IS '使用年限';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."xzqhdm" IS '行政区划代码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."xzqhmc" IS '行政区划名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."ssglzxbm" IS '所属管理中心编码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."ssglzxmc" IS '所属管理中心名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."yyrq" IS '营业日期';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."cws" IS '车位数';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sfszlkk" IS '是否设置了卡口';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."cdzs" IS '充电桩数';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sfcyfw" IS '是否餐饮服务';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sftgzsfw" IS '是否提供住宿服务';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sftgqxfw" IS '是否提供汽修服务';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sftgcsfw" IS '是否提供超市服务';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sftgjyfw" IS '是否提供加油服务';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."sftgcshfw" IS '是否提供厕所服务';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."lyxt" IS '来源系统';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."load_time" IS '加载日期';
COMMENT ON COLUMN "carmonit"."dwd_lczt_fwqjcxx"."all_col_pk" IS '全字段MD5';

CREATE TABLE "carmonit"."dwd_lczt_sfsjcxx" (
  "agent_pk" varchar(255),
  "yxtzj" varchar(255),
  "sfsbm" varchar(255),
  "sfsmc" varchar(255),
  "jd" varchar(255),
  "wd" varchar(255),
  "sslxbh" varchar(255),
  "sslxmc" varchar(255),
  "ssldbh" varchar(255),
  "ssldmc" varchar(255),
  "sczh_k" varchar(255),
  "sczh_n" varchar(255),
  "ssglzxbm" varchar(255),
  "ssglzxmc" varchar(255),
  "lyxt" varchar(255),
  "load_time" varchar(255),
  "all_col_pk" varchar(255)
);
COMMENT ON TABLE "carmonit"."dwd_lczt_sfsjcxx" IS '收费所基础信息';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."agent_pk" IS '代理主键';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."yxtzj" IS '源系统主键';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."sfsbm" IS '收费所编码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."sfsmc" IS '收费所名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."jd" IS '经度';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."wd" IS '纬度';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."sslxbh" IS '所属路线编号';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."sslxmc" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."ssldbh" IS '所属路段编号';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."ssldmc" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."sczh_k" IS '所处桩号(K格式)';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."sczh_n" IS '所处桩号(数值格式)';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."ssglzxbm" IS '所属管理中心编码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."ssglzxmc" IS '所属管理中心名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."lyxt" IS '来源系统';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."load_time" IS '加载日期';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfsjcxx"."all_col_pk" IS '全字段MD5';

CREATE TABLE "carmonit"."dwd_lczt_sfzjcxx" (
  "agent_pk" varchar(255),
  "yxtzj" varchar(255),
  "sfzdm" varchar(255),
  "sfzmc" varchar(255),
  "jd" varchar(255),
  "wd" varchar(255),
  "sslxbh" varchar(255),
  "sslxmc" varchar(255),
  "ssldbh" varchar(255),
  "ssldmc" varchar(255),
  "sczh_k" varchar(255),
  "sczh_n" varchar(255),
  "ssglzxbm" varchar(255),
  "ssglzxmc" varchar(255),
  "lyxt" varchar(255),
  "load_time" varchar(255),
  "all_col_pk" varchar(255)
);
COMMENT ON TABLE "carmonit"."dwd_lczt_sfzjcxx" IS '收费站基础信息';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."agent_pk" IS '代理主键';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."yxtzj" IS '源系统主键';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."sfzdm" IS '收费站代码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."sfzmc" IS '收费站名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."jd" IS '经度';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."wd" IS '纬度';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."sslxbh" IS '所属路线编号';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."sslxmc" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."ssldbh" IS '所属路段编号';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."ssldmc" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."sczh_k" IS '所处桩号(K格式)';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."sczh_n" IS '所处桩号(数值格式)';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."ssglzxbm" IS '所属管理中心编码';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."ssglzxmc" IS '所属管理中心名称';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."lyxt" IS '来源系统';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."load_time" IS '加载日期';
COMMENT ON COLUMN "carmonit"."dwd_lczt_sfzjcxx"."all_col_pk" IS '全字段MD5';

CREATE TABLE "carmonit"."flow_apply_info" (
  "id" varchar(50) NOT NULL,
  "bill_oid" varchar(100),
  "buss_type" varchar(100),
  "flow_ruid" varchar(100),
  "msg_title" varchar(400),
  "msg_context" text,
  "msg_type" char(1),
  "msg_url" varchar(100),
  "apply_name" varchar(100),
  "current_oid" varchar(50),
  "pc_oid" varchar(50),
  "back_col1" varchar(200),
  "back_col2" varchar(100),
  "back_col3" varchar(100),
  "flow_status" varchar(50) DEFAULT '1',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "entrust_info" varchar(2048),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."flow_apply_info" IS '我的申请';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."bill_oid" IS '单据OID';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."buss_type" IS '业务类型-字典';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."flow_ruid" IS '流程实例ID';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."msg_context" IS '内容';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."msg_type" IS '消息类型(1:通知业务，2:办理业务)';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."msg_url" IS '处理的URL';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."apply_name" IS '申请人';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."current_oid" IS '当前节点OID(流程节点OID)';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."pc_oid" IS '批次OID';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."back_col3" IS '备用字段3';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."flow_status" IS '流程状态(1起草中2审批中3审批通过4退回修改5审批拒绝)';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."eps_id" IS '创建人所在科室';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."flow_apply_info"."entrust_info" IS '流程委托数据, json数组';

CREATE TABLE "carmonit"."flow_current_node" (
  "id" varchar(50) NOT NULL,
  "flow_oid" varchar(50),
  "current_oid" varchar(50),
  "node_order" integer,
  "node_key" varchar(50),
  "node_name" varchar(100),
  "config_type" char(1),
  "config_id" varchar(200),
  "config_name" varchar(200),
  "bill_oid" varchar(100),
  "auit_emp_oid" varchar(100),
  "auit_emp_name" varchar(100),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "back_col3" varchar(100),
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."flow_current_node" IS '流程_当前节点表';
COMMENT ON COLUMN "carmonit"."flow_current_node"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."flow_current_node"."flow_oid" IS '流程OID';
COMMENT ON COLUMN "carmonit"."flow_current_node"."current_oid" IS '当前节点OID(流程节点OID)';
COMMENT ON COLUMN "carmonit"."flow_current_node"."node_order" IS '节点顺序';
COMMENT ON COLUMN "carmonit"."flow_current_node"."node_key" IS '节点KEY';
COMMENT ON COLUMN "carmonit"."flow_current_node"."node_name" IS '节点名称';
COMMENT ON COLUMN "carmonit"."flow_current_node"."config_type" IS '当前流程类型(字典：1人员2角色3其他)';
COMMENT ON COLUMN "carmonit"."flow_current_node"."config_id" IS '节点配置id';
COMMENT ON COLUMN "carmonit"."flow_current_node"."config_name" IS '节点配置名称';
COMMENT ON COLUMN "carmonit"."flow_current_node"."bill_oid" IS '单据OID';
COMMENT ON COLUMN "carmonit"."flow_current_node"."auit_emp_oid" IS '处理人ID';
COMMENT ON COLUMN "carmonit"."flow_current_node"."auit_emp_name" IS '处理人名称';
COMMENT ON COLUMN "carmonit"."flow_current_node"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."flow_current_node"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."flow_current_node"."back_col3" IS '备用字段3';
COMMENT ON COLUMN "carmonit"."flow_current_node"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."flow_current_node"."eps_id" IS '创建人所在科室';
COMMENT ON COLUMN "carmonit"."flow_current_node"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."flow_current_node"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."flow_current_node"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."flow_current_node"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."flow_current_node"."update_time" IS '更新时间';

CREATE TABLE "carmonit"."flow_list" (
  "id" varchar(50) NOT NULL,
  "bill_oid" varchar(100),
  "buss_type" varchar(100),
  "task_id" varchar(100),
  "flow_ruid" varchar(100),
  "current_oid" varchar(50),
  "sh_user" varchar(100),
  "sh_key" varchar(50),
  "sh_value" varchar(50),
  "sh_context" text,
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "back_col3" varchar(100),
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."flow_list" IS '审核历史记录';
COMMENT ON COLUMN "carmonit"."flow_list"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."flow_list"."bill_oid" IS '单据OID';
COMMENT ON COLUMN "carmonit"."flow_list"."buss_type" IS '流程类型';
COMMENT ON COLUMN "carmonit"."flow_list"."task_id" IS '任务ID';
COMMENT ON COLUMN "carmonit"."flow_list"."flow_ruid" IS '流程实例ID';
COMMENT ON COLUMN "carmonit"."flow_list"."current_oid" IS '当前节点OID(流程节点OID)';
COMMENT ON COLUMN "carmonit"."flow_list"."sh_user" IS '审核人';
COMMENT ON COLUMN "carmonit"."flow_list"."sh_key" IS '审核结论KEY（T同意F拒绝R退回S提交）';
COMMENT ON COLUMN "carmonit"."flow_list"."sh_value" IS '审核结论（T同意F拒绝R退回S提交）';
COMMENT ON COLUMN "carmonit"."flow_list"."sh_context" IS '内容';
COMMENT ON COLUMN "carmonit"."flow_list"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."flow_list"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."flow_list"."back_col3" IS '备用字段3';
COMMENT ON COLUMN "carmonit"."flow_list"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."flow_list"."eps_id" IS '创建人所在科室';
COMMENT ON COLUMN "carmonit"."flow_list"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."flow_list"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."flow_list"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."flow_list"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."flow_list"."update_time" IS '更新时间';

CREATE TABLE "carmonit"."flow_message_dispose" (
  "id" varchar(50) NOT NULL,
  "mid" varchar(50),
  "buss_id" varchar(100),
  "buss_name" varchar(100),
  "msg_status" char(1),
  "hang_time" timestamp,
  "dispose_other" varchar(100),
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."flow_message_dispose" IS '系统消息处理人';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."mid" IS '消息外键';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."buss_id" IS '处理对象ID';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."buss_name" IS '处理对象名称, 业务流消息-处理人id';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."msg_status" IS '消息状态（1：已办理，2：未办理）';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."hang_time" IS '处理时间';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."dispose_other" IS '其他';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."eps_id" IS '创建人所在科室';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."flow_message_dispose"."update_time" IS '更新时间';

CREATE TABLE "carmonit"."flow_message_info" (
  "id" varchar(50) NOT NULL,
  "bill_oid" varchar(100),
  "buss_type" varchar(100),
  "flow_ruid" varchar(100),
  "msg_title" varchar(400),
  "msg_context" text,
  "msg_type" char(1),
  "msg_url" varchar(100),
  "pc_oid" varchar(50),
  "apply_name" varchar(100),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "back_col3" varchar(100),
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "message_no" varchar(64),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."flow_message_info" IS '系统内部消息';
COMMENT ON COLUMN "carmonit"."flow_message_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."flow_message_info"."bill_oid" IS '单据OID';
COMMENT ON COLUMN "carmonit"."flow_message_info"."buss_type" IS '业务类型-字典';
COMMENT ON COLUMN "carmonit"."flow_message_info"."flow_ruid" IS '流程实例ID';
COMMENT ON COLUMN "carmonit"."flow_message_info"."msg_context" IS '内容';
COMMENT ON COLUMN "carmonit"."flow_message_info"."msg_type" IS '消息类型(1:通知业务，2:办理业务)';
COMMENT ON COLUMN "carmonit"."flow_message_info"."msg_url" IS '处理的URL';
COMMENT ON COLUMN "carmonit"."flow_message_info"."pc_oid" IS '批次OID';
COMMENT ON COLUMN "carmonit"."flow_message_info"."apply_name" IS '申请人';
COMMENT ON COLUMN "carmonit"."flow_message_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."flow_message_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."flow_message_info"."back_col3" IS '备用字段3';
COMMENT ON COLUMN "carmonit"."flow_message_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."flow_message_info"."eps_id" IS '创建人所在科室';
COMMENT ON COLUMN "carmonit"."flow_message_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."flow_message_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."flow_message_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."flow_message_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."flow_message_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."flow_message_info"."message_no" IS '消息编号';

CREATE TABLE "carmonit"."flow_name" (
  "id" varchar(50) NOT NULL,
  "flow_key" varchar(100),
  "flow_title" varchar(100),
  "flow_context" text,
  "buss_name" varchar(100),
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  "flow_business_type" varchar(8),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."flow_name" IS '流程名称';
COMMENT ON COLUMN "carmonit"."flow_name"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."flow_name"."flow_key" IS '流程KEY';
COMMENT ON COLUMN "carmonit"."flow_name"."flow_title" IS '流程名称';
COMMENT ON COLUMN "carmonit"."flow_name"."flow_context" IS '内容';
COMMENT ON COLUMN "carmonit"."flow_name"."buss_name" IS '业务名称';
COMMENT ON COLUMN "carmonit"."flow_name"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."flow_name"."eps_id" IS '创建人所在科室';
COMMENT ON COLUMN "carmonit"."flow_name"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."flow_name"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."flow_name"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."flow_name"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."flow_name"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."flow_name"."tenant_id" IS '租户单位id';
COMMENT ON COLUMN "carmonit"."flow_name"."flow_business_type" IS '流程业务类型';

CREATE TABLE "carmonit"."flow_template" (
  "id" varchar(50) NOT NULL,
  "flow_oid" varchar(50),
  "flow_type" char(1) DEFAULT '1',
  "node_order" integer,
  "node_key" varchar(50),
  "node_name" varchar(100),
  "next_node_oid" varchar(50),
  "previous_node_oid" varchar(50),
  "return_num" integer,
  "return_node_oid" varchar(50),
  "config_condtion" varchar(100),
  "config_type" char(1),
  "config_id" varchar(200),
  "config_name" varchar(200),
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."flow_template" IS '流程节点';
COMMENT ON COLUMN "carmonit"."flow_template"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."flow_template"."flow_oid" IS '流程OID';
COMMENT ON COLUMN "carmonit"."flow_template"."flow_type" IS '当前流程类型(字典：1正常流程2会签流程)';
COMMENT ON COLUMN "carmonit"."flow_template"."node_order" IS '节点顺序';
COMMENT ON COLUMN "carmonit"."flow_template"."node_key" IS '节点KEY';
COMMENT ON COLUMN "carmonit"."flow_template"."node_name" IS '节点名称';
COMMENT ON COLUMN "carmonit"."flow_template"."next_node_oid" IS '下一节点OID(-1为当前为最后一个节点)';
COMMENT ON COLUMN "carmonit"."flow_template"."previous_node_oid" IS '上一节点OID(0为开始节点)';
COMMENT ON COLUMN "carmonit"."flow_template"."return_num" IS '驳回到第几步 0 是发起人';
COMMENT ON COLUMN "carmonit"."flow_template"."return_node_oid" IS '驳回节点OID';
COMMENT ON COLUMN "carmonit"."flow_template"."config_condtion" IS '节点配置条件';
COMMENT ON COLUMN "carmonit"."flow_template"."config_type" IS '当前流程类型(字典：1人员2角色3其他)';
COMMENT ON COLUMN "carmonit"."flow_template"."config_id" IS '节点配置id';
COMMENT ON COLUMN "carmonit"."flow_template"."config_name" IS '节点配置名称';
COMMENT ON COLUMN "carmonit"."flow_template"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."flow_template"."eps_id" IS '创建人所在科室';
COMMENT ON COLUMN "carmonit"."flow_template"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."flow_template"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."flow_template"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."flow_template"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."flow_template"."update_time" IS '更新时间';

CREATE TABLE "carmonit"."gantry_car" (
  "id" varchar(50) NOT NULL,
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "gantry_station_id" varchar(100),
  "gantryt_station" varchar(100),
  "gantry_time" timestamp,
  "file_ids" varchar(500),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."gantry_car" IS '门架拍识查询';
COMMENT ON COLUMN "carmonit"."gantry_car"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."gantry_car"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."gantry_car"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."gantry_car"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."gantry_car"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."gantry_car"."in_station_id" IS '入口站id';
COMMENT ON COLUMN "carmonit"."gantry_car"."in_station" IS '入口站';
COMMENT ON COLUMN "carmonit"."gantry_car"."in_time" IS '通行时间';
COMMENT ON COLUMN "carmonit"."gantry_car"."gantry_station_id" IS '门架id';
COMMENT ON COLUMN "carmonit"."gantry_car"."gantryt_station" IS '门架名称';
COMMENT ON COLUMN "carmonit"."gantry_car"."gantry_time" IS '经过时间';
COMMENT ON COLUMN "carmonit"."gantry_car"."file_ids" IS '图片(附件ids)';
COMMENT ON COLUMN "carmonit"."gantry_car"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."gantry_car"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."gantry_car"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."gantry_car"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."gantry_car"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."gantry_car"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."gantry_car"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."gantry_car"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."gantry_car"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."gantry_car"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."gantry_car"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."gantry_car"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."gantry_trade_info" (
  "id" varchar(50) NOT NULL,
  "car_no" varchar(100),
  "car_type" varchar(50),
  "car_vehicle" varchar(50),
  "car_num" integer,
  "in_station_id" varchar(100),
  "in_station" varchar(100),
  "in_time" timestamp,
  "out_station_id" varchar(100),
  "out_station" varchar(100),
  "out_time" timestamp,
  "charge_type" varchar(10),
  "amount" numeric(19,2),
  "back_col1" varchar(100),
  "back_col2" varchar(100),
  "remark" varchar(500),
  "status" varchar(10) DEFAULT '0',
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."gantry_trade_info" IS '门架交易查询';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."car_no" IS '车牌号';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."car_type" IS '车型';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."car_vehicle" IS '车种';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."car_num" IS '轴数';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."in_station_id" IS '入门架id';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."in_station" IS '入门架';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."in_time" IS '入门时间';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."out_station_id" IS '出口门架id';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."out_station" IS '出口门架';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."out_time" IS '出口时间';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."charge_type" IS '交易类型（字典：1出口交易2逃费补缴）';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."amount" IS '收费金额';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."back_col1" IS '备用字段1';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."back_col2" IS '备用字段2';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."status" IS '状态（0正常1停用）';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."gantry_trade_info"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."gen_table" (
  "table_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "table_name" varchar(200) DEFAULT '',
  "table_comment" varchar(500) DEFAULT '',
  "sub_table_name" varchar(64),
  "sub_table_fk_name" varchar(64),
  "class_name" varchar(100) DEFAULT '',
  "tpl_category" varchar(200) DEFAULT 'crud',
  "package_name" varchar(100),
  "module_name" varchar(30),
  "business_name" varchar(30),
  "function_name" varchar(50),
  "function_author" varchar(50),
  "gen_type" char(1) DEFAULT '0',
  "gen_path" varchar(200) DEFAULT '/',
  "options" varchar(1000),
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500),
  PRIMARY KEY ("table_id")
);
COMMENT ON TABLE "carmonit"."gen_table" IS '代码生成业务表';
COMMENT ON COLUMN "carmonit"."gen_table"."table_id" IS '编号';
COMMENT ON COLUMN "carmonit"."gen_table"."table_name" IS '表名称';
COMMENT ON COLUMN "carmonit"."gen_table"."table_comment" IS '表描述';
COMMENT ON COLUMN "carmonit"."gen_table"."sub_table_name" IS '关联子表的表名';
COMMENT ON COLUMN "carmonit"."gen_table"."sub_table_fk_name" IS '子表关联的外键名';
COMMENT ON COLUMN "carmonit"."gen_table"."class_name" IS '实体类名称';
COMMENT ON COLUMN "carmonit"."gen_table"."tpl_category" IS '使用的模板（crud单表操作 tree树表操作）';
COMMENT ON COLUMN "carmonit"."gen_table"."package_name" IS '生成包路径';
COMMENT ON COLUMN "carmonit"."gen_table"."module_name" IS '生成模块名';
COMMENT ON COLUMN "carmonit"."gen_table"."business_name" IS '生成业务名';
COMMENT ON COLUMN "carmonit"."gen_table"."function_name" IS '生成功能名';
COMMENT ON COLUMN "carmonit"."gen_table"."function_author" IS '生成功能作者';
COMMENT ON COLUMN "carmonit"."gen_table"."gen_type" IS '生成代码方式（0zip压缩包 1自定义路径）';
COMMENT ON COLUMN "carmonit"."gen_table"."gen_path" IS '生成路径（不填默认项目路径）';
COMMENT ON COLUMN "carmonit"."gen_table"."options" IS '其它生成选项';
COMMENT ON COLUMN "carmonit"."gen_table"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."gen_table"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."gen_table"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."gen_table"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."gen_table"."remark" IS '备注';

CREATE TABLE "carmonit"."gen_table_column" (
  "column_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "table_id" varchar(64),
  "column_name" varchar(200),
  "column_comment" varchar(500),
  "column_type" varchar(100),
  "java_type" varchar(500),
  "java_field" varchar(200),
  "is_pk" char(1),
  "is_increment" char(1),
  "is_required" char(1),
  "is_insert" char(1),
  "is_edit" char(1),
  "is_list" char(1),
  "is_query" char(1),
  "query_type" varchar(200) DEFAULT 'EQ',
  "html_type" varchar(200),
  "dict_type" varchar(200) DEFAULT '',
  "sort" integer,
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "link_table_id" bigint,
  "single_selection" varchar(8),
  "multiple_selections" varchar(8),
  "dialog_search_column_ids" varchar(1024),
  "dialog_list_column_ids" varchar(1024),
  "field_map_string" varchar(2048),
  PRIMARY KEY ("column_id")
);
COMMENT ON TABLE "carmonit"."gen_table_column" IS '代码生成业务表字段';
COMMENT ON COLUMN "carmonit"."gen_table_column"."column_id" IS '编号';
COMMENT ON COLUMN "carmonit"."gen_table_column"."table_id" IS '归属表编号';
COMMENT ON COLUMN "carmonit"."gen_table_column"."column_name" IS '列名称';
COMMENT ON COLUMN "carmonit"."gen_table_column"."column_comment" IS '列描述';
COMMENT ON COLUMN "carmonit"."gen_table_column"."column_type" IS '列类型';
COMMENT ON COLUMN "carmonit"."gen_table_column"."java_type" IS 'JAVA类型';
COMMENT ON COLUMN "carmonit"."gen_table_column"."java_field" IS 'JAVA字段名';
COMMENT ON COLUMN "carmonit"."gen_table_column"."is_pk" IS '是否主键（1是）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."is_increment" IS '是否自增（1是）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."is_required" IS '是否必填（1是）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."is_insert" IS '是否为插入字段（1是）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."is_edit" IS '是否编辑字段（1是）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."is_list" IS '是否列表字段（1是）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."is_query" IS '是否查询字段（1是）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."query_type" IS '查询方式（等于、不等于、大于、小于、范围）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."html_type" IS '显示类型（文本框、文本域、下拉框、复选框、单选框、日期控件）';
COMMENT ON COLUMN "carmonit"."gen_table_column"."dict_type" IS '字典类型';
COMMENT ON COLUMN "carmonit"."gen_table_column"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."gen_table_column"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."gen_table_column"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."gen_table_column"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."gen_table_column"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."gen_table_column"."link_table_id" IS '关联表id';
COMMENT ON COLUMN "carmonit"."gen_table_column"."single_selection" IS '是否生成 单选 Dialog, 0 => 不生成, 1 => 生成';
COMMENT ON COLUMN "carmonit"."gen_table_column"."multiple_selections" IS '是否生成 多选 Dialog, 0 => 不生成, 1 => 生成';
COMMENT ON COLUMN "carmonit"."gen_table_column"."dialog_search_column_ids" IS 'dialog 搜索字段ids, 多个使用逗号拼接';
COMMENT ON COLUMN "carmonit"."gen_table_column"."dialog_list_column_ids" IS 'dialog 列表字段ids, 多个使用逗号拼接';
COMMENT ON COLUMN "carmonit"."gen_table_column"."field_map_string" IS '字段映射 规则 : 当前表字段id:关联表映射id, 当前表字段id:关联表映射id .......';

CREATE TABLE "carmonit"."geometry" (
  "id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "lxbh" varchar(255),
  "lxfx" varchar(255),
  "qdzh" real,
  "zdzh" real,
  "paths" text,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."geometry" IS '路线经纬度';
COMMENT ON COLUMN "carmonit"."geometry"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."geometry"."lxbh" IS '路线编号';
COMMENT ON COLUMN "carmonit"."geometry"."lxfx" IS '路线方向';
COMMENT ON COLUMN "carmonit"."geometry"."qdzh" IS '起点桩号';
COMMENT ON COLUMN "carmonit"."geometry"."zdzh" IS '终点桩号';
COMMENT ON COLUMN "carmonit"."geometry"."paths" IS '经纬度';

CREATE TABLE "carmonit"."ods_cxzt_fwqclls" (
  "big_id" bigint NOT NULL,
  "datauuid" varchar(50),
  "targetpicurl" text,
  "vehiclebrand" varchar(128),
  "platepicurl" text,
  "rollvehiclestype" varchar(64),
  "plateno" varchar(64),
  "directionname" varchar(64),
  "platetype" varchar(64),
  "dangmark" varchar(16),
  "crosstime" timestamp,
  "axles" varchar(128),
  "devicename" varchar(128),
  "ipaddress" varchar(64),
  "servicename" varchar(128),
  "vehicletype" varchar(64),
  "load_time" varchar(32),
  "grade_level" varchar(64)
);
COMMENT ON TABLE "carmonit"."ods_cxzt_fwqclls" IS '服务区车辆流水';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."targetpicurl" IS '抓拍照片url';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."vehiclebrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."platepicurl" IS '车牌照片';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."rollvehiclestype" IS '车类型';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."plateno" IS '车牌';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."directionname" IS '方向名称';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."dangmark" IS '是否危化品车';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."crosstime" IS '通过时间（分区字段）';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."axles" IS '坐标';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."devicename" IS '设备名称';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."ipaddress" IS 'IP地址';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."servicename" IS '服务区名称';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."vehicletype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."load_time" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_cxzt_fwqclls"."grade_level" IS '分类分级';

CREATE TABLE "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01" (
  "big_id" varchar(255) NOT NULL,
  "actualfeeclass" varchar(50),
  "axlecount" integer,
  "createtime" timestamp,
  "discountfee" integer,
  "electricalpercentage" integer,
  "enaxlecount" integer,
  "entime" timestamp,
  "entolllanehex" varchar(100),
  "entolllaneid" varchar(100),
  "entollstationid" varchar(100),
  "entollstationname" text,
  "envehicleclass" integer,
  "envehicleid" varchar(100),
  "envehicleidcolor" varchar(50),
  "envehicletype" integer,
  "enweight" integer,
  "entryoperatorid" varchar(100),
  "extime" timestamp,
  "extolllaneid" varchar(100),
  "extollstationid" varchar(100),
  "extollstationname" varchar(100),
  "exvehicleclass" integer,
  "exvehicleid" varchar(100),
  "exvehicletype" integer,
  "exweight" integer,
  "exitid" text,
  "fee" integer,
  "feeboardplay" varchar(50),
  "feemileage" integer,
  "feerate" varchar(50),
  "fusiondesc" text,
  "fusionflag" text,
  "id" text,
  "identification" text,
  "identifyvehicleid" text,
  "identifyvehicleidcolor" text,
  "lanetype" text,
  "mediano" text,
  "mediatype" text,
  "nocardcount" integer,
  "obuid" text,
  "obusign" text,
  "obutotalamount" integer,
  "obutotaldiscountamount" integer,
  "operid" text,
  "params" text,
  "passid" text,
  "paycardid" text,
  "payfee" integer,
  "paytype" varchar(100),
  "provfee" integer,
  "provtranscount" integer,
  "provincecount" integer,
  "receivetime" timestamp,
  "shift" text,
  "shortfee" integer,
  "shortfeemileage" integer,
  "signstatus" text,
  "spcrateversion" text,
  "specialtype" text,
  "splitprovince" text,
  "tac" text,
  "terminalno" text,
  "terminaltransno" text,
  "transfee" integer,
  "transpaytype" text,
  "transtype" text,
  "vehiclesign" text,
  "vehiclesignid" text,
  "vid" text,
  "load_time" timestamp,
  "grade_level" integer,
  PRIMARY KEY ("big_id")
);
COMMENT ON TABLE "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01" IS '交易流水';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."actualfeeclass" IS '实际计费方式';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."axlecount" IS '车轴数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."createtime" IS '创建时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."discountfee" IS '优惠金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."electricalpercentage" IS '单片式OBU/CPC卡电量百分比';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."enaxlecount" IS '入口车轴数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."entime" IS '入站时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."entolllanehex" IS '入口车道hex';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."entolllaneid" IS '入口车道ID';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."entollstationid" IS '入口收费站编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."entollstationname" IS '入口收费站名称';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."envehicleclass" IS '入口车种';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."envehicleid" IS '入口车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."envehicleidcolor" IS '入口车牌号+颜色';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."envehicletype" IS '入口车型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."enweight" IS '入口称重';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."entryoperatorid" IS '入口操作人员id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."extime" IS '出站时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."extolllaneid" IS '出口车道号编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."extollstationid" IS '出口收费站编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."extollstationname" IS '出口收费站名称';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."exvehicleclass" IS '出口车种';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."exvehicleid" IS '出口车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."exvehicletype" IS '出口车型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."exweight" IS '出口称重';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."exitid" IS '出口id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."fee" IS '费用';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."feeboardplay" IS '费显显示信息';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."feemileage" IS '收费里程';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."feerate" IS '交易金额占比';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."fusiondesc" IS '融合描述';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."fusionflag" IS '融合标识,';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."id" IS 'ID';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."identification" IS '开票标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."identifyvehicleid" IS '出口识别车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."identifyvehicleidcolor" IS '出口识别车牌号+颜色';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."lanetype" IS '出口车道类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."mediano" IS '介质编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."mediatype" IS '通行介质';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."nocardcount" IS '标签无卡累计次数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."obuid" IS 'OBU序号编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."obusign" IS 'OBU 单/双片标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."obutotalamount" IS '0BU 总累计交易金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."obutotaldiscountamount" IS 'OBU累计优惠后通行费金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."operid" IS '操作id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."params" IS '参数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."passid" IS '通行id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."paycardid" IS '支付id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."payfee" IS '应收总额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."paytype" IS '支付类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."provtranscount" IS '本省交易成功次数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."provincecount" IS '通行省份个数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."receivetime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."shift" IS '工班号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."shortfee" IS '最短收费金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."shortfeemileage" IS '最短路径里程数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."signstatus" IS '标记状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."spcrateversion" IS '全网最小费额费率版本号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."specialtype" IS '特殊类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."splitprovince" IS '多条省内交易信息';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."tac" IS 'TAC码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."terminalno" IS '终端机编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."terminaltransno" IS 'PSAM卡脱机交易序列号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."transfee" IS '卡面扣费金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."transpaytype" IS '交易支付类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."transtype" IS '交易类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."vehiclesign" IS '车辆识别标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."vehiclesignid" IS '车牌识别流水号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."vid" IS '车牌号ID';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."load_time" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_gantry_fusion_01"."grade_level" IS '分类分级';

CREATE TABLE "carmonit"."ods_lwzxsfsj_fee_records_01" (
  "big_id" varchar(50) NOT NULL,
  "algorithmidentifier" varchar(100),
  "antennaid" varchar(100),
  "axlecount" integer,
  "balanceafter" numeric(18,2),
  "balancebefore" numeric(18,2),
  "cardfeesumafter" numeric(18,2),
  "cardfeesumbefore" numeric(18,2),
  "computerorder" varchar(100),
  "consumetime" integer,
  "cpucardid" varchar(100),
  "cpucardtype" varchar(100),
  "cpuenddate" varchar(20),
  "cpuissueid" varchar(100),
  "cpunetid" varchar(100),
  "cpustartdate" varchar(20),
  "cpuvehicleplate" varchar(100),
  "cpuvehicletype" varchar(100),
  "cpuversion" varchar(100),
  "dealstatus" varchar(100),
  "discountfee" numeric(18,2),
  "discountfeegroup" text,
  "enlanetype" varchar(100),
  "entime" timestamp,
  "entolllaneid" varchar(100),
  "entollstationhex" varchar(100),
  "fee" numeric(18,2),
  "feecalcresult" text,
  "feecalcspecial" varchar(100),
  "feecalcspecials" text,
  "feegroup" text,
  "feeinfo1" text,
  "feeinfo2" text,
  "feeinfo3" text,
  "feemileage" numeric(18,2),
  "feeprovbeginhex" varchar(100),
  "feespare1" varchar(100),
  "feespare2" varchar(100),
  "feevehicletype" varchar(100),
  "gantryhex" varchar(100),
  "gantryhexopposite" varchar(100),
  "gantryid" varchar(100),
  "gantryordernum" integer,
  "gantrytype" varchar(100),
  "holidaystate" varchar(100),
  "hourbatchno" varchar(100),
  "keyversion" varchar(100),
  "lastgantryhex" varchar(100),
  "lastgantrytime" timestamp,
  "matchstatus" varchar(100),
  "mediatype" varchar(100),
  "nocardtimesafter" integer,
  "nocardtimesbefore" integer,
  "obuelectrical" integer,
  "obuenddate" varchar(20),
  "obufeesumafter" numeric(18,2),
  "obufeesumbefore" numeric(18,2),
  "obuinfotyperead" varchar(100),
  "obuinfotypewrite" varchar(100),
  "obuissueid" varchar(100),
  "obulastgantryhex" varchar(100),
  "obulastgantrytime" timestamp,
  "obumac" varchar(100),
  "obumileageafter" numeric(18,2),
  "obumileagebefore" numeric(18,2),
  "obupassstate" varchar(100),
  "obupayfeesumafter" numeric(18,2),
  "obupayfeesumbefore" numeric(18,2),
  "obuprovfeesumafter" numeric(18,2),
  "obuprovfeesumbefore" numeric(18,2),
  "obuprovpayfeesumafter" numeric(18,2),
  "obuprovpayfeesumbefore" numeric(18,2),
  "obuprovtradesuccnumafter" integer,
  "obuprovtradesuccnumbefore" integer,
  "obusign" varchar(100),
  "obusn" varchar(100),
  "obustartdate" varchar(20),
  "obustate" varchar(100),
  "obutotaltradesuccnumafter" integer,
  "obutotaltradesuccnumbefore" integer,
  "obutraderesult" varchar(100),
  "obuvehicleplate" varchar(100),
  "obuvehicletype" varchar(100),
  "obuversion" varchar(100),
  "params" text,
  "passid" varchar(100),
  "passstate" varchar(100),
  "pathfitflag" varchar(100),
  "payfee" numeric(18,2),
  "payfeegroup" text,
  "pcrsuversion" varchar(100),
  "provminfee" numeric(18,2),
  "provincenumafter" integer,
  "provincenumbefore" integer,
  "ratecompute" varchar(100),
  "ratefitcount" integer,
  "rateversion" varchar(100),
  "readciphertextverify" varchar(100),
  "receivetime" timestamp,
  "servicetype" varchar(100),
  "stationdbtime" timestamp,
  "stationdealtime" timestamp,
  "stationmatchtime" timestamp,
  "stationvalidtime" timestamp,
  "tac" varchar(100),
  "terminalno" varchar(100),
  "terminaltransno" varchar(100),
  "tollintervalid" text,
  "tollintervalsign" varchar(100),
  "totalweight" numeric(18,2),
  "tradeid" varchar(100),
  "tradereadciphertext" text,
  "traderesult" varchar(100),
  "tradetype" varchar(100),
  "tradewriteciphertext" text,
  "transfee" numeric(18,2),
  "transno" varchar(100),
  "transtime" timestamp,
  "transtype" varchar(100),
  "validstatus" varchar(100),
  "vehicleclass" varchar(100),
  "vehiclehight" numeric(18,2),
  "vehiclelength" numeric(18,2),
  "vehicleplate" varchar(100),
  "vehicleseat" varchar(100),
  "vehiclesign" varchar(100),
  "vehicletype" varchar(100),
  "vehicleusertype" varchar(100),
  "vehiclewidth" numeric(18,2),
  "verifycode" varchar(100),
  "load_time" timestamp,
  "grade_level" integer,
  "readcipherverify" text,
  "tradewritecipher" text,
  "tradereadcipher" text,
  "cid" varchar(64),
  PRIMARY KEY ("big_id")
);
COMMENT ON TABLE "carmonit"."ods_lwzxsfsj_fee_records_01" IS '收费记录表';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."algorithmidentifier" IS '算法标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."antennaid" IS '天线ID编号(天线头编号)';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."axlecount" IS '车轴数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."balanceafter" IS '交易后余额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."balancebefore" IS '交易前余额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cardfeesumafter" IS '本次交易后卡片累计金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cardfeesumbefore" IS '本次交易前卡片累计金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."computerorder" IS '控制器序号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."consumetime" IS '交易耗时（单位：ms）';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpucardid" IS 'CPU卡编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpucardtype" IS 'CPU卡类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpuenddate" IS 'CPU截止日期';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpuissueid" IS 'CPU卡片发行方标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpunetid" IS 'CPU卡片网络编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpustartdate" IS 'CPU起始日期';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpuvehicleplate" IS 'CPU 内车牌号码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpuvehicletype" IS 'CPU内车型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cpuversion" IS 'CPU用户卡版本号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."dealstatus" IS '处理状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."discountfee" IS '优惠金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."discountfeegroup" IS '优惠金额组合';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."enlanetype" IS '入口车道类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."entime" IS '进站时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."entolllaneid" IS '进站收费站车道号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."entollstationhex" IS '进站收费站hex编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."fee" IS '费用';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feecalcresult" IS '计费模块响应计费结果';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feecalcspecial" IS '计费接口特情值';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feecalcspecials" IS '计费特情值组合';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feegroup" IS '交易金额组合';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feeinfo1" IS '计费信息1';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feeinfo2" IS '计费信息2';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feeinfo3" IS '计费信息3';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feemileage" IS '收费里程';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feeprovbeginhex" IS '本省计费起点';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feespare1" IS '计费协议保留字段1';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feespare2" IS '计费协议保留字段2';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."feevehicletype" IS '计费车型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."gantryhex" IS '门架Hex值';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."gantryhexopposite" IS '对向门架Hex值';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."gantryid" IS '门架编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."gantryordernum" IS '门架顺序号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."gantrytype" IS '门架类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."holidaystate" IS '节假日状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."hourbatchno" IS '小时批次号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."keyversion" IS '消费密钥版本号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."lastgantryhex" IS '上一个门架的hex编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."lastgantrytime" IS '通过上一个门架的时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."matchstatus" IS '匹配状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."mediatype" IS '通行介质类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."nocardtimesafter" IS '本次交易后累计无卡次数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."nocardtimesbefore" IS '本次交易前累计无卡次数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuelectrical" IS 'OBU/CPC卡电量百分比';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuenddate" IS 'OBU/CPC截止日期';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obufeesumafter" IS '本次交易后标签累计实收金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obufeesumbefore" IS '本次交易前标签累计实收金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuinfotyperead" IS '读取标签入口信息类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuinfotypewrite" IS '本次写入标签入口信息类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuissueid" IS 'OBU/CPC发行方标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obulastgantryhex" IS 'OBU中上一个门架HEX';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obulastgantrytime" IS 'OBU中通过上一个门架时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obumac" IS 'OBU /CPC物理地址';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obumileageafter" IS '本次交易后标签累计里程';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obumileagebefore" IS '本次交易前标签累计里程';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obupassstate" IS '标签入口状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obupayfeesumafter" IS '本次交易后标签累计应收金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obupayfeesumbefore" IS '本次交易前标签累计应收金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuprovfeesumafter" IS '本次交易后标签累计金额（省内）';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuprovfeesumbefore" IS '本次交易前标签累计金额 （省内）';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuprovpayfeesumafter" IS '本次交易后标签累计应收金额（省内）';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuprovpayfeesumbefore" IS '本次交易前标签累计应收金额（省内）';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuprovtradesuccnumafter" IS '省内本次交易后标签累计写入成功数量';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuprovtradesuccnumbefore" IS '省内本次交易前标签累计写入成功数量';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obusign" IS 'OBU 单/双片标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obusn" IS 'OBU/CPC序号编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obustartdate" IS 'OBU/CPC起始日期';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obustate" IS 'OBU/CPC状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obutotaltradesuccnumafter" IS '本次交易后标签累计写入成功总量';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obutotaltradesuccnumbefore" IS '本次交易前标签累计写入成功总量';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obutraderesult" IS '标签写入结果';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuvehicleplate" IS 'obu车牌';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuvehicletype" IS 'obu车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."obuversion" IS 'OBU/CPC版本号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."passid" IS '通行id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."passstate" IS '通行状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."pathfitflag" IS '本次计费拟合结果标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."payfee" IS '应收金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."payfeegroup" IS '应收金额组合';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."pcrsuversion" IS 'PC-RSU接口协议版本号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."provminfee" IS '本省累计通行金额参考';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."provincenumafter" IS '本次交易后累计省份数量';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."provincenumbefore" IS '本次交易前累计省份数量';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."ratecompute" IS '计费模块计费模式';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."ratefitcount" IS '计费模块拟合点总数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."rateversion" IS '计费模块和计费参数版本号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."readciphertextverify" IS '本次交易读取的EF04加密摘要验证结果';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."receivetime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."servicetype" IS '交易的服务类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."stationdbtime" IS '门架后台入库时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."stationdealtime" IS '门架后台处理时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."stationmatchtime" IS '门架后台匹配时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."stationvalidtime" IS '门架后台去重时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tac" IS 'TAC码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."terminalno" IS '终端机编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."terminaltransno" IS 'PSAM卡脱机交易序列号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tollintervalid" IS '收费单元编号组合';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tollintervalsign" IS '收费单元处理标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."totalweight" IS '车货总重';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tradeid" IS '计费交易编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tradereadciphertext" IS '本次交易读取的EF04加密摘要';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."traderesult" IS '卡片复合交易结果';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tradetype" IS '交易类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tradewriteciphertext" IS '本次交易生成的EF04加密摘要';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."transfee" IS '卡面扣费金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."transno" IS 'IC卡交易序号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."transtime" IS '计费交易时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."transtype" IS '交易类型标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."validstatus" IS '去重状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehicleclass" IS '车种';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehiclehight" IS '车高';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehiclelength" IS '车长';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehicleplate" IS '车牌号+类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehicleseat" IS '车辆座位数/载重';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehiclesign" IS '车辆状态标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehicletype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehicleusertype" IS '车辆用户类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."vehiclewidth" IS '车宽';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."verifycode" IS '校验码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."load_time" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."grade_level" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."readcipherverify" IS '本次交易读取的EF04加密摘要验证结果';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tradewritecipher" IS '本次交易生成的EF04加密摘要';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."tradereadcipher" IS '本次交易读取的EF04加密摘要';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_records_01"."cid" IS 'cid';

CREATE TABLE "carmonit"."ods_lwzxsfsj_fee_station_enter_01" (
  "big_id" bigint NOT NULL,
  "cardid" varchar(100),
  "electricalpercentage" integer,
  "enaxlecount" integer,
  "entime" timestamp,
  "entolllanehex" varchar(100),
  "entolllaneid" varchar(100),
  "entollstationid" varchar(100),
  "enweight" numeric(18,2),
  "id" varchar(100),
  "identifyvehicleid" varchar(100),
  "lanetype" varchar(100),
  "mediatype" varchar(100),
  "operid" varchar(100),
  "operationmedia" varchar(100),
  "params" text,
  "passid" varchar(100),
  "receivetime" timestamp,
  "shift" varchar(100),
  "signstatus" varchar(100),
  "specialtype" varchar(100),
  "tac" varchar(100),
  "terminalno" varchar(100),
  "terminaltransno" varchar(100),
  "transfee" numeric(18,2),
  "transtype" varchar(100),
  "vcount" integer,
  "vehicleclass" varchar(100),
  "vehicleid" varchar(100),
  "vehiclesign" varchar(100),
  "vehiclesignid" varchar(100),
  "vehicletype" varchar(100),
  "load_time" timestamp,
  "grade_level" varchar(100),
  "cid" varchar(64)
);
COMMENT ON TABLE "carmonit"."ods_lwzxsfsj_fee_station_enter_01" IS '收费站入口数据表';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."cardid" IS 'CPC卡或ETC卡的编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."electricalpercentage" IS '单片式OBU/CPC卡电量百分比';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."enaxlecount" IS '入站车轴数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."entime" IS '入站时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."entolllanehex" IS '入口车道hex';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."entolllaneid" IS '入口车道id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."entollstationid" IS '入口收费站编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."enweight" IS '入口称重';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."id" IS 'ID';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."identifyvehicleid" IS '车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."lanetype" IS '车道类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."mediatype" IS '介质类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."operid" IS '操作id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."operationmedia" IS '作业媒介';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."params" IS '参数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."passid" IS '通行id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."receivetime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."shift" IS '工班号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."signstatus" IS '标记状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."specialtype" IS '特殊类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."tac" IS 'TAC码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."terminalno" IS '终端机编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."terminaltransno" IS 'PSAM卡脱机交易序列号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."transfee" IS '交易金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."transtype" IS '交易类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."vcount" IS '总数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."vehicleclass" IS '车种';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."vehicleid" IS '车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."vehiclesign" IS '车辆识别标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."vehiclesignid" IS '车牌识别流水号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."vehicletype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."load_time" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."grade_level" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_enter_01"."cid" IS 'cid';

CREATE TABLE "carmonit"."ods_lwzxsfsj_fee_station_exit_01" (
  "big_id" varchar(50) NOT NULL,
  "actualfeeclass" text,
  "axlecount" smallint,
  "discountfee" integer,
  "electricalpercentage" smallint,
  "enaxlecount" smallint,
  "entime" timestamp,
  "entolllanehex" text,
  "entolllaneid" text,
  "entollstationid" text,
  "entollstationname" text,
  "envehicleclass" smallint,
  "envehicleid" text,
  "envehicletype" smallint,
  "enweight" integer,
  "entryoperatorid" text,
  "extime" timestamp,
  "extolllaneid" text,
  "extollstationid" text,
  "extollstationname" text,
  "exvehicleclass" smallint,
  "exvehicleid" text,
  "exvehicletype" smallint,
  "exweight" integer,
  "fee" integer,
  "feeboardplay" text,
  "feemileage" integer,
  "feerate" numeric(10,4),
  "id" text,
  "identification" text,
  "identifyvehicleid" text,
  "lanetype" text,
  "mediano" text,
  "mediatype" text,
  "nocardcount" smallint,
  "obuid" text,
  "obusign" text,
  "obutotalamount" integer,
  "obutotaldiscountamount" integer,
  "operid" text,
  "params" text,
  "passid" text,
  "paycardid" text,
  "payfee" integer,
  "paytype" text,
  "provfee" integer,
  "provtranscount" smallint,
  "provincecount" smallint,
  "receivetime" timestamp,
  "shift" text,
  "shortfee" integer,
  "shortfeemileage" integer,
  "signstatus" text,
  "spcrateversion" text,
  "specialtype" text,
  "splitprovince" text,
  "tac" text,
  "terminalno" text,
  "terminaltransno" text,
  "transfee" integer,
  "transpaytype" text,
  "transtype" text,
  "vehiclesign" text,
  "vehiclesignid" text,
  "load_time" timestamp,
  "grade_level" text,
  "cid" varchar(64),
  PRIMARY KEY ("big_id")
);
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."actualfeeclass" IS '实际计费方式';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."axlecount" IS '车轴数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."discountfee" IS '优惠金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."electricalpercentage" IS '单片式OBU/CPC卡电量百分比';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."enaxlecount" IS '入站车轴数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."entime" IS '进站时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."entolllanehex" IS '入口车道hex';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."entolllaneid" IS '进站收费站车道号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."entollstationid" IS '入口收费站编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."entollstationname" IS '入口收费站名称';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."envehicleclass" IS '入口车种';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."envehicleid" IS '入口车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."envehicletype" IS '入口车型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."enweight" IS '入口称重';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."entryoperatorid" IS '入口操作人员id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."extime" IS '出站时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."extolllaneid" IS '出口车道号编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."extollstationid" IS '出口收费站编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."extollstationname" IS '出口收费站名称';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."exvehicleclass" IS '出口车种';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."exvehicleid" IS '出口车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."exvehicletype" IS '出口车型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."exweight" IS '出口称重';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."fee" IS '费用';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."feeboardplay" IS '费显显示信息';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."feemileage" IS '收费里程';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."feerate" IS '交易金额占比';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."id" IS 'ID';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."identification" IS '开票标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."identifyvehicleid" IS '车牌号+车牌类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."lanetype" IS '车道类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."mediano" IS '介质编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."mediatype" IS '通行介质类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."nocardcount" IS '标签无卡累计次数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."obuid" IS 'OBU序号编码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."obusign" IS 'OBU 单/双片标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."obutotalamount" IS '0BU 总累计交易金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."obutotaldiscountamount" IS 'OBU累计优惠后通行费金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."operid" IS '操作id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."params" IS '参数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."passid" IS '通行id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."paycardid" IS '支付id';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."payfee" IS '应收金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."paytype" IS '支付类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."provtranscount" IS '本省交易成功次数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."provincecount" IS '通行省份个数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."receivetime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."shift" IS '工班号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."shortfee" IS '最短收费金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."shortfeemileage" IS '最短路径里程数';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."signstatus" IS '标记状态';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."spcrateversion" IS '全网最小费额费率版本号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."specialtype" IS '特殊类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."splitprovince" IS '多条省内交易信息';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."tac" IS 'TAC码';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."terminalno" IS '终端机编号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."terminaltransno" IS 'PSAM卡脱机交易序列号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."transfee" IS '卡面扣费金额';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."transpaytype" IS '交易支付类型';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."transtype" IS '交易类型标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."vehiclesign" IS '车辆状态标识';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."vehiclesignid" IS '车牌识别流水号';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."load_time" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."grade_level" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_lwzxsfsj_fee_station_exit_01"."cid" IS 'cid';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_202508" (
  "big_id" varchar(50) NOT NULL,
  "datasource" varchar(128),
  "cameratype" varchar(128),
  "deviceid" varchar(128),
  "gantrycode" varchar(128),
  "gantryname" varchar(128),
  "roadcode" varchar(128),
  "roadname" varchar(128),
  "sectioncode" varchar(128),
  "sectionname" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" varchar(128),
  "orgname" varchar(128),
  "hexcode" varchar(128),
  "direction" smallint,
  "pileno" varchar(128),
  "lon" numeric(9,6),
  "lat" numeric(9,6),
  "deviceip" varchar(128),
  "siteid" integer,
  "laneid" smallint,
  "snapshottimeunix" bigint,
  "snapshottime" timestamp,
  "receivedtimeunix" bigint,
  "receivedtime" timestamp,
  "platenumber" varchar(128),
  "platecolor" varchar(128),
  "platecolorcode" smallint,
  "platetype" varchar(128),
  "platetypecode" smallint,
  "plateconfidence" smallint,
  "carbrand" varchar(128),
  "carcolor" varchar(128),
  "carcolorcode" smallint,
  "cartype" varchar(128),
  "cartypecode" smallint,
  "cardirection" varchar(128),
  "snappicturepath" text,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "reserve3" varchar(50),
  PRIMARY KEY ("big_id")
);
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."datasource" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."cameratype" IS '设备类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."deviceid" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."gantrycode" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."gantryname" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."roadcode" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."roadname" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."sectioncode" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."sectionname" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."tollcode" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."tollname" IS '所属收费站名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."orgcode" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."orgname" IS '所属管理中心机构名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."hexcode" IS '门架二进制编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."direction" IS '方向（0: 上行，1: 下行）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."pileno" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."lat" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."deviceip" IS '设备IP';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."laneid" IS '车道编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."snapshottimeunix" IS '抓拍时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."receivedtimeunix" IS '接收时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."receivedtime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."platenumber" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."platetypecode" IS '车牌类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."plateconfidence" IS '车牌置信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."carbrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."carcolor" IS '车辆颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."carcolorcode" IS '车辆颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."cartypecode" IS '车辆类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."cardirection" IS '行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."snappicturepath" IS '图片路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."loadtime" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."gradelevel" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."datauuid" IS 'uuid';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202508"."reserve3" IS '备用字段';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_202611" (
  "big_id" varchar(50) NOT NULL,
  "datasource" varchar(128),
  "cameratype" varchar(128),
  "deviceid" varchar(128),
  "gantrycode" varchar(128),
  "gantryname" varchar(128),
  "roadcode" varchar(128),
  "roadname" varchar(128),
  "sectioncode" varchar(128),
  "sectionname" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" varchar(128),
  "orgname" varchar(128),
  "hexcode" varchar(128),
  "direction" smallint,
  "pileno" varchar(128),
  "lon" numeric(9,6),
  "lat" numeric(9,6),
  "deviceip" varchar(128),
  "siteid" integer,
  "laneid" smallint,
  "snapshottimeunix" bigint,
  "snapshottime" timestamp,
  "receivedtimeunix" bigint,
  "receivedtime" timestamp,
  "platenumber" varchar(128),
  "platecolor" varchar(128),
  "platecolorcode" smallint,
  "platetype" varchar(128),
  "platetypecode" smallint,
  "plateconfidence" smallint,
  "carbrand" varchar(128),
  "carcolor" varchar(128),
  "carcolorcode" smallint,
  "cartype" varchar(128),
  "cartypecode" smallint,
  "cardirection" varchar(128),
  "snappicturepath" text,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "reserve3" varchar(50),
  PRIMARY KEY ("big_id")
);
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."datasource" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."cameratype" IS '设备类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."deviceid" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."gantrycode" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."gantryname" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."roadcode" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."roadname" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."sectioncode" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."sectionname" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."tollcode" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."tollname" IS '所属收费站名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."orgcode" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."orgname" IS '所属管理中心机构名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."hexcode" IS '门架二进制编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."direction" IS '方向（0: 上行，1: 下行）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."pileno" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."lat" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."deviceip" IS '设备IP';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."laneid" IS '车道编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."snapshottimeunix" IS '抓拍时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."receivedtimeunix" IS '接收时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."receivedtime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."platenumber" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."platetypecode" IS '车牌类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."plateconfidence" IS '车牌置信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."carbrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."carcolor" IS '车辆颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."carcolorcode" IS '车辆颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."cartypecode" IS '车辆类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."cardirection" IS '行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."snappicturepath" IS '图片路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."loadtime" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."gradelevel" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."datauuid" IS 'uuid';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202611"."reserve3" IS '备用字段';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_202612" (
  "big_id" varchar(50) NOT NULL,
  "datasource" varchar(128),
  "cameratype" varchar(128),
  "deviceid" varchar(128),
  "gantrycode" varchar(128),
  "gantryname" varchar(128),
  "roadcode" varchar(128),
  "roadname" varchar(128),
  "sectioncode" varchar(128),
  "sectionname" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" varchar(128),
  "orgname" varchar(128),
  "hexcode" varchar(128),
  "direction" smallint,
  "pileno" varchar(128),
  "lon" numeric(9,6),
  "lat" numeric(9,6),
  "deviceip" varchar(128),
  "siteid" integer,
  "laneid" smallint,
  "snapshottimeunix" bigint,
  "snapshottime" timestamp,
  "receivedtimeunix" bigint,
  "receivedtime" timestamp,
  "platenumber" varchar(128),
  "platecolor" varchar(128),
  "platecolorcode" smallint,
  "platetype" varchar(128),
  "platetypecode" smallint,
  "plateconfidence" smallint,
  "carbrand" varchar(128),
  "carcolor" varchar(128),
  "carcolorcode" smallint,
  "cartype" varchar(128),
  "cartypecode" smallint,
  "cardirection" varchar(128),
  "snappicturepath" text,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "reserve3" varchar(50),
  PRIMARY KEY ("big_id")
);
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."datasource" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."cameratype" IS '设备类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."deviceid" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."gantrycode" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."gantryname" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."roadcode" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."roadname" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."sectioncode" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."sectionname" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."tollcode" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."tollname" IS '所属收费站名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."orgcode" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."orgname" IS '所属管理中心机构名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."hexcode" IS '门架二进制编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."direction" IS '方向（0: 上行，1: 下行）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."pileno" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."lat" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."deviceip" IS '设备IP';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."laneid" IS '车道编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."snapshottimeunix" IS '抓拍时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."receivedtimeunix" IS '接收时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."receivedtime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."platenumber" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."platetypecode" IS '车牌类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."plateconfidence" IS '车牌置信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."carbrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."carcolor" IS '车辆颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."carcolorcode" IS '车辆颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."cartypecode" IS '车辆类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."cardirection" IS '行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."snappicturepath" IS '图片路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."loadtime" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."gradelevel" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."datauuid" IS 'uuid';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202612"."reserve3" IS '备用字段';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_202701" (
  "big_id" varchar(50) NOT NULL,
  "datasource" varchar(128),
  "cameratype" varchar(128),
  "deviceid" varchar(128),
  "gantrycode" varchar(128),
  "gantryname" varchar(128),
  "roadcode" varchar(128),
  "roadname" varchar(128),
  "sectioncode" varchar(128),
  "sectionname" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" varchar(128),
  "orgname" varchar(128),
  "hexcode" varchar(128),
  "direction" smallint,
  "pileno" varchar(128),
  "lon" numeric(9,6),
  "lat" numeric(9,6),
  "deviceip" varchar(128),
  "siteid" integer,
  "laneid" smallint,
  "snapshottimeunix" bigint,
  "snapshottime" timestamp,
  "receivedtimeunix" bigint,
  "receivedtime" timestamp,
  "platenumber" varchar(128),
  "platecolor" varchar(128),
  "platecolorcode" smallint,
  "platetype" varchar(128),
  "platetypecode" smallint,
  "plateconfidence" smallint,
  "carbrand" varchar(128),
  "carcolor" varchar(128),
  "carcolorcode" smallint,
  "cartype" varchar(128),
  "cartypecode" smallint,
  "cardirection" varchar(128),
  "snappicturepath" text,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "reserve3" varchar(50),
  PRIMARY KEY ("big_id")
);
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."datasource" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."cameratype" IS '设备类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."deviceid" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."gantrycode" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."gantryname" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."roadcode" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."roadname" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."sectioncode" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."sectionname" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."tollcode" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."tollname" IS '所属收费站名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."orgcode" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."orgname" IS '所属管理中心机构名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."hexcode" IS '门架二进制编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."direction" IS '方向（0: 上行，1: 下行）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."pileno" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."lat" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."deviceip" IS '设备IP';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."laneid" IS '车道编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."snapshottimeunix" IS '抓拍时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."receivedtimeunix" IS '接收时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."receivedtime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."platenumber" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."platetypecode" IS '车牌类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."plateconfidence" IS '车牌置信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."carbrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."carcolor" IS '车辆颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."carcolorcode" IS '车辆颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."cartypecode" IS '车辆类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."cardirection" IS '行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."snappicturepath" IS '图片路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."loadtime" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."gradelevel" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."datauuid" IS 'uuid';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202701"."reserve3" IS '备用字段';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_202702" (
  "big_id" varchar(50) NOT NULL,
  "datasource" varchar(128),
  "cameratype" varchar(128),
  "deviceid" varchar(128),
  "gantrycode" varchar(128),
  "gantryname" varchar(128),
  "roadcode" varchar(128),
  "roadname" varchar(128),
  "sectioncode" varchar(128),
  "sectionname" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" varchar(128),
  "orgname" varchar(128),
  "hexcode" varchar(128),
  "direction" smallint,
  "pileno" varchar(128),
  "lon" numeric(9,6),
  "lat" numeric(9,6),
  "deviceip" varchar(128),
  "siteid" integer,
  "laneid" smallint,
  "snapshottimeunix" bigint,
  "snapshottime" timestamp,
  "receivedtimeunix" bigint,
  "receivedtime" timestamp,
  "platenumber" varchar(128),
  "platecolor" varchar(128),
  "platecolorcode" smallint,
  "platetype" varchar(128),
  "platetypecode" smallint,
  "plateconfidence" smallint,
  "carbrand" varchar(128),
  "carcolor" varchar(128),
  "carcolorcode" smallint,
  "cartype" varchar(128),
  "cartypecode" smallint,
  "cardirection" varchar(128),
  "snappicturepath" text,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "reserve3" varchar(50),
  PRIMARY KEY ("big_id")
);
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."datasource" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."cameratype" IS '设备类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."deviceid" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."gantrycode" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."gantryname" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."roadcode" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."roadname" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."sectioncode" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."sectionname" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."tollcode" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."tollname" IS '所属收费站名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."orgcode" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."orgname" IS '所属管理中心机构名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."hexcode" IS '门架二进制编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."direction" IS '方向（0: 上行，1: 下行）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."pileno" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."lat" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."deviceip" IS '设备IP';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."laneid" IS '车道编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."snapshottimeunix" IS '抓拍时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."receivedtimeunix" IS '接收时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."receivedtime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."platenumber" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."platetypecode" IS '车牌类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."plateconfidence" IS '车牌置信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."carbrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."carcolor" IS '车辆颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."carcolorcode" IS '车辆颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."cartypecode" IS '车辆类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."cardirection" IS '行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."snappicturepath" IS '图片路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."loadtime" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."gradelevel" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."datauuid" IS 'uuid';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_202702"."reserve3" IS '备用字段';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_addcode" (
  "big_id" varchar(50) NOT NULL,
  "datasource" varchar(128),
  "cameratype" varchar(128),
  "deviceid" varchar(128),
  "gantrycode" varchar(128),
  "gantryname" varchar(128),
  "roadcode" varchar(128),
  "roadname" varchar(128),
  "sectioncode" varchar(128),
  "sectionname" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" varchar(128),
  "orgname" varchar(128),
  "hexcode" varchar(128),
  "direction" smallint,
  "pileno" varchar(128),
  "lon" numeric(9,6),
  "lat" numeric(9,6),
  "deviceip" varchar(128),
  "siteid" integer,
  "laneid" smallint,
  "snapshottimeunix" bigint,
  "snapshottime" timestamp,
  "receivedtimeunix" bigint,
  "receivedtime" timestamp,
  "platenumber" varchar(128),
  "platecolor" varchar(128),
  "platecolorcode" smallint,
  "platetype" varchar(128),
  "platetypecode" smallint,
  "plateconfidence" smallint,
  "carbrand" varchar(128),
  "carcolor" varchar(128),
  "carcolorcode" smallint,
  "cartype" varchar(128),
  "cartypecode" smallint,
  "cardirection" varchar(128),
  "snappicturepath" text,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "reserve3" varchar(50),
  PRIMARY KEY ("big_id")
);
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."datasource" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."cameratype" IS '设备类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."deviceid" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."gantrycode" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."gantryname" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."roadcode" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."roadname" IS '所属路线名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."sectioncode" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."sectionname" IS '所属路段名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."tollcode" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."tollname" IS '所属收费站名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."orgcode" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."orgname" IS '所属管理中心机构名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."hexcode" IS '门架二进制编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."direction" IS '方向（0: 上行，1: 下行）';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."pileno" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."lat" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."deviceip" IS '设备IP';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."laneid" IS '车道编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."snapshottimeunix" IS '抓拍时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."receivedtimeunix" IS '接收时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."receivedtime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."platenumber" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."platetypecode" IS '车牌类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."plateconfidence" IS '车牌置信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."carbrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."carcolor" IS '车辆颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."carcolorcode" IS '车辆颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."cartypecode" IS '车辆类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."cardirection" IS '行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."snappicturepath" IS '图片路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."loadtime" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."gradelevel" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."datauuid" IS 'uuid';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_addcode"."reserve3" IS '备用字段';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode" (
  "big_id" bigint NOT NULL,
  "deviceip" varchar(128),
  "tailcapturetimeunix" bigint,
  "tailcapturetime" timestamp,
  "extendattribute" text,
  "smallsideimagewidth" smallint,
  "axletype" varchar(128),
  "smallsideimageheight" smallint,
  "platecolorcode" smallint,
  "platecolor" varchar(128),
  "cover" varchar(128),
  "averageauthoritative" smallint,
  "headlanecode" smallint,
  "specialvehicle" smallint,
  "carlength" smallint,
  "resulttype" varchar(128),
  "carhight" smallint,
  "carmodelscode" smallint,
  "carmodels" varchar(128),
  "laneposition" varchar(128),
  "firstauthoritative" smallint,
  "tailplateimageheight" smallint,
  "axlecount" smallint,
  "plateimagewidth" smallint,
  "specialclass" varchar(128),
  "tailplatenumber" varchar(128),
  "tailimage" varchar(128),
  "sidecapturetimeunix" bigint,
  "sidecapturetime" timestamp,
  "sidelanecode" smallint,
  "wheelbase" smallint,
  "attached" text,
  "wheelcount" smallint,
  "guid" varchar(128),
  "sideimagewidth" smallint,
  "plateimageheight" smallint,
  "datasource" varchar(128),
  "carclass" varchar(128),
  "gantryid" varchar(128),
  "smallsideimage" varchar(128),
  "headimageheight" smallint,
  "sidescenetypecode" smallint,
  "sidescenetype" varchar(128),
  "tailimagewidth" smallint,
  "envstate" varchar(128),
  "headscenetypecode" smallint,
  "headscenetype" varchar(128),
  "sidedrivingdirectioncode" smallint,
  "sidedrivingdirection" varchar(128),
  "sideimageheight" smallint,
  "speed" varchar(128),
  "tailplateimage" varchar(128),
  "headdrivingdirectioncode" smallint,
  "headdrivingdirection" varchar(128),
  "cartype" varchar(128),
  "plateimage" varchar(128),
  "changelane" varchar(128),
  "sideimage" varchar(128),
  "tailplateposition" varchar(128),
  "headimagewidth" smallint,
  "headimage" varchar(128),
  "carweight" smallint,
  "tailimageheight" smallint,
  "devicecode" varchar(128),
  "platenumber" varchar(128),
  "tailplatecolorcode" smallint,
  "tailplatecolor" varchar(128),
  "uploadtimeunix" bigint,
  "uploadtime" timestamp,
  "impostoraxlecount" smallint,
  "taillanecode" smallint,
  "siteid" smallint,
  "headcapturetimeunix" bigint,
  "headcapturetime" timestamp,
  "plateposition" varchar(128),
  "tailplateimagewidth" smallint,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "reserve1" varchar(50),
  "reserve2" varchar(50),
  "reserve3" varchar(50)
);
COMMENT ON TABLE "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode" IS '省界抓拍';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."smallsideimageheight" IS '小侧图高度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."cover" IS '遮挡信息';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."averageauthoritative" IS '平均可信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headlanecode" IS '车头车道号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."specialvehicle" IS '特殊车辆标识';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."carlength" IS '车长';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."resulttype" IS '结果类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."carhight" IS '车高';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."carmodelscode" IS '车型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."carmodels" IS '车型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."laneposition" IS '车道位置';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."firstauthoritative" IS '首字可信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailplateimageheight" IS '车尾车牌图高度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."axlecount" IS '车轴数';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."plateimagewidth" IS '车牌图宽度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."specialclass" IS '特殊类别';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailplatenumber" IS '车尾车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailimage" IS '车尾图路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sidecapturetimeunix" IS '车身图采集时间(Unix时间戳)';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sidecapturetime" IS '车身图采集时间(可读格式)';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sidelanecode" IS '车身车道号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."wheelbase" IS '轴距';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."attached" IS '附加信息';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."wheelcount" IS '车轮数量';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."guid" IS '全局唯一标识符';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sideimagewidth" IS '车身图宽度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."plateimageheight" IS '车牌图高度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."datasource" IS '数据来源';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."carclass" IS '车辆分类';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."gantryid" IS '门架编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."smallsideimage" IS '小侧图路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headimageheight" IS '车头图高度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sidescenetypecode" IS '车侧拍摄场景编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sidescenetype" IS '车侧拍摄场景';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailimagewidth" IS '车尾图宽度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."envstate" IS '环境状态';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headscenetypecode" IS '车头拍摄场景编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headscenetype" IS '车头拍摄场景';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sidedrivingdirectioncode" IS '车侧行驶方向编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sidedrivingdirection" IS '车侧行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sideimageheight" IS '车身图高度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."speed" IS '车速';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailplateimage" IS '车尾车牌图路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headdrivingdirectioncode" IS '车头行驶方向编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headdrivingdirection" IS '车头行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."plateimage" IS '车牌图路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."changelane" IS '变道信息';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."sideimage" IS '车身图路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailplateposition" IS '车尾车牌位置';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headimagewidth" IS '车头图宽度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headimage" IS '车头图路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."carweight" IS '车重';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailimageheight" IS '车尾图高度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."devicecode" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."platenumber" IS '车牌号码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailplatecolorcode" IS '车尾车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailplatecolor" IS '车尾车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."uploadtimeunix" IS '上传时间(Unix时间戳)';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."uploadtime" IS '上传时间(可读格式)';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."impostoraxlecount" IS '假轴数';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."taillanecode" IS '车尾车道号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headcapturetimeunix" IS '车头图采集时间(Unix时间戳)';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."headcapturetime" IS '车头图采集时间(可读格式)';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."plateposition" IS '车牌位置';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_provcapture_addcode"."tailplateimagewidth" IS '车尾车牌图宽度';

CREATE TABLE "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode" (
  "big_id" bigint NOT NULL,
  "datasource" varchar(128),
  "cameratype" varchar(128),
  "deviceid" varchar(128),
  "deviceip" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" bigint,
  "siteid" integer,
  "laneid" smallint,
  "snapshottimeunix" bigint,
  "snapshottime" timestamp,
  "receivedtimeunix" bigint,
  "receivedtime" timestamp,
  "platenumber" varchar(128),
  "platecolorcode" smallint,
  "platecolor" varchar(128),
  "platetypecode" smallint,
  "platetype" varchar(128),
  "plateconfidence" smallint,
  "carbrand" varchar(128),
  "carcolorcode" smallint,
  "carcolor" varchar(128),
  "cartypecode" smallint,
  "cartype" varchar(128),
  "cardirectioncode" smallint,
  "cardirection" varchar(128),
  "snappicturepath" text,
  "loadtime" timestamp,
  "gradelevel" smallint,
  "datauuid" varchar(50),
  "maindirection" varchar(50),
  "maindirectionname" varchar(50),
  "reserve3" varchar(50)
);
COMMENT ON TABLE "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode" IS '收费站抓拍';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."datasource" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."cameratype" IS '设备类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."deviceid" IS '设备编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."deviceip" IS '设备IP';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."tollcode" IS '收费站编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."tollname" IS '收费站名称';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."orgcode" IS '组织机构编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."laneid" IS '车道编号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."snapshottimeunix" IS '抓拍时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."snapshottime" IS '抓拍时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."receivedtimeunix" IS '接收时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."receivedtime" IS '接收时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."platenumber" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."platecolorcode" IS '车牌颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."platecolor" IS '车牌颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."platetypecode" IS '车牌类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."platetype" IS '车牌类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."plateconfidence" IS '车牌置信度';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."carbrand" IS '车辆品牌';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."carcolorcode" IS '车辆颜色编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."carcolor" IS '车辆颜色';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."cartypecode" IS '车辆类型编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."cartype" IS '车辆类型';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."cardirectioncode" IS '行驶方向编码';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."cardirection" IS '行驶方向';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."snappicturepath" IS '图片路径';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."loadtime" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_rt_szdn_snapshot_flow_stationcapture_addcode"."gradelevel" IS '分类分级';

CREATE TABLE "carmonit"."ods_szdn_gantry" (
  "id" varchar(50) NOT NULL,
  "gantry_code" text,
  "gantry_name" text,
  "road_code" varchar(40),
  "section_code" varchar(200),
  "toll_code" varchar(200),
  "org_code" text,
  "hex_code" text,
  "direction" varchar(4),
  "pile_no" varchar(200),
  "lon" text,
  "lat" text,
  "remark" text,
  "is_virtual" varchar(4),
  "mileage" text,
  "boundary_gantry_type" varchar(4),
  "gantry_type" varchar(4),
  "city_code" text,
  "district_name" text,
  "belong_group" varchar(4),
  "gantry_code_merge" text,
  "gantry_name_alias" text,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."ods_szdn_gantry" IS '门架信息表';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."gantry_code" IS '门架编号（分离）';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."gantry_name" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."road_code" IS '所属路线编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."section_code" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."toll_code" IS '所属收费站编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."org_code" IS '所属管理中心机构编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."hex_code" IS '门架二进制编号';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."direction" IS '方向（0: 上行，1: 下行）';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."pile_no" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."lon" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."lat" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."is_virtual" IS '是否虚门架（0：否，1：是）';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."mileage" IS '里程';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."boundary_gantry_type" IS '边界门架类型（0：边界入口门架，1：边界出口门架）';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."gantry_type" IS '门架类型（0：收费门架，1：交调门架）';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."city_code" IS '城市编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."district_name" IS '行政区名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."belong_group" IS '是否属于集团，0：否；1：是';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."gantry_code_merge" IS '门架编号';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry"."gantry_name_alias" IS '门架别名';

CREATE TABLE "carmonit"."ods_szdn_gantry_ip" (
  "id" bigint NOT NULL,
  "gantry_code" varchar(64) NOT NULL,
  "gantry_name" varchar(128) NOT NULL,
  "org_code" varchar(64) NOT NULL,
  "ip" varchar(64) NOT NULL,
  "brand" varchar(64),
  "type" varchar(10),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."ods_szdn_gantry_ip" IS '省界设备ip表';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry_ip"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry_ip"."gantry_code" IS '门架编号';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry_ip"."gantry_name" IS '门架名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry_ip"."org_code" IS '机构编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry_ip"."ip" IS '设备ip';
COMMENT ON COLUMN "carmonit"."ods_szdn_gantry_ip"."type" IS '类型1是省界门架';

CREATE TABLE "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure" (
  "datasource" varchar(50),
  "datatype" varchar(10),
  "plateno" varchar(30),
  "siteid" text,
  "location" varchar(50),
  "driveno" integer,
  "platecolor" varchar(20),
  "platecolorcode" varchar(20),
  "platetype" varchar(20),
  "platetypecode" varchar(20),
  "vehiclecolor" varchar(20),
  "vehiclecolorcode" varchar(20),
  "vehicletype" varchar(20),
  "vehicletypecode" varchar(20),
  "vehiclespeed" integer,
  "isoverweight" integer,
  "axlenum" integer,
  "overweight" integer,
  "vehicleweight" integer,
  "limitweight" integer,
  "checktimeunix" bigint,
  "checktime" timestamp,
  "axlemodel" integer,
  "loadrate" double precision,
  "axlearray" text,
  "weighingimagesarry" text,
  "load_time" timestamp,
  "grade_level" integer,
  "datauuid" varchar(50),
  "reserve1" varchar(50),
  "reserve2" varchar(50),
  "reserve3" varchar(50)
);
COMMENT ON TABLE "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure" IS '省界称重';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."datasource" IS '数据来源';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."datatype" IS '数据类型';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."plateno" IS '车牌号';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."siteid" IS '站点ID';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."location" IS '设备地点';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."driveno" IS '车道号';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."platecolor" IS '车牌颜色索引';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."platecolorcode" IS '车牌颜色代码';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."platetype" IS '车牌类型索引';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."platetypecode" IS '车牌类型代码';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."vehiclecolor" IS '车辆颜色代号';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."vehiclecolorcode" IS '车辆颜色代码';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."vehicletype" IS '车辆类型代号';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."vehicletypecode" IS '车辆类型代码';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."vehiclespeed" IS '车辆速度（km/h）';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."isoverweight" IS '是否超载';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."axlenum" IS '轴数';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."overweight" IS '超重量（KG）';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."vehicleweight" IS '重量（KG）';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."limitweight" IS '车辆限重（KG）';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."checktimeunix" IS '检测时间Unix格式';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."checktime" IS '检测时间';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."axlemodel" IS '轴型';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."loadrate" IS '超载率';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."axlearray" IS '轴型详细数据';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."weighingimagesarry" IS '图片数组';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."load_time" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."grade_level" IS '分类分级';
COMMENT ON COLUMN "carmonit"."ods_szdn_province_border_vehicle_weight_newstructure"."datauuid" IS 'datauuid';

CREATE TABLE "carmonit"."ods_szdn_section" (
  "id" varchar(50) NOT NULL,
  "road_code" text,
  "road_name" text,
  "section_code" text,
  "section_name" text,
  "start_pile_no" double precision,
  "end_pile_no" double precision,
  "org_code" varchar(200),
  "org_name" text,
  "org_level_code" varchar(200),
  "org_category" varchar(200),
  "mileage" double precision,
  "open_date" timestamp,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."ods_szdn_section" IS '路段信息表';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."road_code" IS '路线编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."road_name" IS '路线名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."section_code" IS '路段编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."section_name" IS '路段名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."start_pile_no" IS '起点桩号';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."end_pile_no" IS '终点桩号';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."org_code" IS '机构代码';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."org_name" IS '机构名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."org_level_code" IS '层级代码';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."org_category" IS '机构分类';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."mileage" IS '里程';
COMMENT ON COLUMN "carmonit"."ods_szdn_section"."open_date" IS '通车日期';

CREATE TABLE "carmonit"."ods_szdn_toll" (
  "id" varchar(50) NOT NULL,
  "road_code" varchar(40),
  "id_card" text,
  "toll_code" varchar(200),
  "toll_name" text,
  "pile_no" varchar(200),
  "org_name" text,
  "hex_code" varchar(200),
  "state_code" varchar(200),
  "org_code" text,
  "longitude" varchar(200),
  "latitude" varchar(200),
  "open_date" timestamp,
  "toll_alias_name" text,
  "in_monitor_resource" text,
  "lane_monitor_resource" text,
  "square_monitor_resource" text,
  "dynamic_monitor_resource" text,
  "toll_code_merge" varchar(200),
  "state_code_merge" varchar(200),
  "toll_name_merge" text,
  "section_code" text,
  "toll_org_code" varchar(200),
  "is_access" char(1),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."ods_szdn_toll" IS '收费站基础信息';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."road_code" IS '路线编号';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."id_card" IS '收费站业务唯一编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."toll_code" IS '收费站编号（内部）';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."toll_name" IS '收费站名称（内部）';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."pile_no" IS '桩号';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."org_name" IS '所属机构名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."hex_code" IS '收费站HEX编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."state_code" IS '国网编号（内部）';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."org_code" IS '机构编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."longitude" IS '经度';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."latitude" IS '纬度';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."open_date" IS '开通日期';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."toll_alias_name" IS '收费站别名';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."in_monitor_resource" IS '入口治超监控资源，多个以英文逗号分割';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."lane_monitor_resource" IS '车道抓拍监控资源，多个以英文逗号分割';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."square_monitor_resource" IS '广场监控资源，多个以英文逗号分割';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."dynamic_monitor_resource" IS '动环监控资源，多个以英文逗号分割';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."toll_code_merge" IS '收费站编号';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."state_code_merge" IS '国网编号';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."toll_name_merge" IS '收费站名称';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."section_code" IS '所属路段编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."toll_org_code" IS '收费站对应机构编码';
COMMENT ON COLUMN "carmonit"."ods_szdn_toll"."is_access" IS '流水是否接入';

CREATE TABLE "carmonit"."ods_szdn_toll_station_ip" (
  "id" bigint NOT NULL,
  "toll_code" varchar(64) NOT NULL,
  "toll_name" varchar(128) NOT NULL,
  "org_code" varchar(64) NOT NULL,
  "ip" varchar(64) NOT NULL,
  "brand" varchar(64),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."ods_szdn_toll_station_ip" IS '收费站ip表';

CREATE TABLE "carmonit"."ods_yhgl_v_base_org" (
  "big_id" varchar(50) NOT NULL,
  "org_code" text NOT NULL,
  "org_name" text,
  "org_short_name" text,
  "org_parent_id" varchar(128),
  "org_level_code" text,
  "org_is_virtual" varchar(80),
  "org_maintenance" varchar(200),
  "org_sequence" integer,
  "org_is_manager" varchar(200),
  "org_is_deleted" varchar(80),
  "org_category" varchar(80),
  "org_is_authorized" varchar(80),
  "org_address" text,
  "org_is_yh_autarky" varchar(200),
  "load_time" timestamp,
  "grade_level" smallint,
  PRIMARY KEY ("big_id")
);
COMMENT ON TABLE "carmonit"."ods_yhgl_v_base_org" IS '机构信息';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_code" IS '机构代码';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_name" IS '机构名称';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_short_name" IS '机构简称';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_parent_id" IS '上级机构ID';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_level_code" IS '层级代码';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_is_virtual" IS '是否虚机构1：虚机构，0：非需机构';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_maintenance" IS '是否是养护类（1：是，0否）';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_sequence" IS '机构顺序';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_is_manager" IS '是否管理单位，主要指是否是路段管理单位(1：是,0：否)';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_is_deleted" IS '是否删除1：是0：否';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_category" IS '机构分类01	集团02公司03管理中心10部门11所12服务区13养护区14站15项目办16信息中心17项目部99其它';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_is_authorized" IS '是否授权机构1：是0：否';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_address" IS '机构地址';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."org_is_yh_autarky" IS '是自营养护单位';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."load_time" IS '加载时间';
COMMENT ON COLUMN "carmonit"."ods_yhgl_v_base_org"."grade_level" IS '分类分级';

CREATE TABLE "carmonit"."qrtz_blob_triggers" (
  "sched_name" varchar(120) NOT NULL,
  "trigger_name" varchar(200) NOT NULL,
  "trigger_group" varchar(200) NOT NULL,
  "blob_data" bytea,
  PRIMARY KEY ("sched_name", "trigger_name", "trigger_group")
);

CREATE TABLE "carmonit"."qrtz_calendars" (
  "sched_name" varchar(120) NOT NULL,
  "calendar_name" varchar(200) NOT NULL,
  "calendar" bytea NOT NULL,
  PRIMARY KEY ("sched_name", "calendar_name")
);

CREATE TABLE "carmonit"."qrtz_cron_triggers" (
  "sched_name" varchar(120) NOT NULL,
  "trigger_name" varchar(200) NOT NULL,
  "trigger_group" varchar(200) NOT NULL,
  "cron_expression" varchar(200) NOT NULL,
  "time_zone_id" varchar(80),
  PRIMARY KEY ("sched_name", "trigger_name", "trigger_group")
);

CREATE TABLE "carmonit"."qrtz_fired_triggers" (
  "sched_name" varchar(120) NOT NULL,
  "entry_id" varchar(95) NOT NULL,
  "trigger_name" varchar(200) NOT NULL,
  "trigger_group" varchar(200) NOT NULL,
  "instance_name" varchar(200) NOT NULL,
  "fired_time" bigint NOT NULL,
  "sched_time" bigint NOT NULL,
  "priority" integer NOT NULL,
  "state" varchar(16) NOT NULL,
  "job_name" varchar(200),
  "job_group" varchar(200),
  "is_nonconcurrent" varchar(1),
  "requests_recovery" varchar(1),
  PRIMARY KEY ("sched_name", "entry_id")
);

CREATE TABLE "carmonit"."qrtz_job_details" (
  "sched_name" varchar(120) NOT NULL,
  "job_name" varchar(200) NOT NULL,
  "job_group" varchar(200) NOT NULL,
  "description" varchar(250),
  "job_class_name" varchar(250) NOT NULL,
  "is_durable" varchar(1) NOT NULL,
  "is_nonconcurrent" varchar(1) NOT NULL,
  "is_update_data" varchar(1) NOT NULL,
  "requests_recovery" varchar(1) NOT NULL,
  "job_data" bytea,
  PRIMARY KEY ("sched_name", "job_name", "job_group")
);

CREATE TABLE "carmonit"."qrtz_locks" (
  "sched_name" varchar(120) NOT NULL,
  "lock_name" varchar(40) NOT NULL,
  PRIMARY KEY ("sched_name", "lock_name")
);

CREATE TABLE "carmonit"."qrtz_paused_trigger_grps" (
  "sched_name" varchar(120) NOT NULL,
  "trigger_group" varchar(200) NOT NULL,
  PRIMARY KEY ("sched_name", "trigger_group")
);

CREATE TABLE "carmonit"."qrtz_scheduler_state" (
  "sched_name" varchar(120) NOT NULL,
  "instance_name" varchar(200) NOT NULL,
  "last_checkin_time" bigint NOT NULL,
  "checkin_interval" bigint NOT NULL,
  PRIMARY KEY ("sched_name", "instance_name")
);

CREATE TABLE "carmonit"."qrtz_simple_triggers" (
  "sched_name" varchar(120) NOT NULL,
  "trigger_name" varchar(200) NOT NULL,
  "trigger_group" varchar(200) NOT NULL,
  "repeat_count" bigint NOT NULL,
  "repeat_interval" bigint NOT NULL,
  "times_triggered" bigint NOT NULL,
  PRIMARY KEY ("sched_name", "trigger_name", "trigger_group")
);

CREATE TABLE "carmonit"."qrtz_simprop_triggers" (
  "sched_name" varchar(120) NOT NULL,
  "trigger_name" varchar(200) NOT NULL,
  "trigger_group" varchar(200) NOT NULL,
  "str_prop_1" varchar(512),
  "str_prop_2" varchar(512),
  "str_prop_3" varchar(512),
  "int_prop_1" integer,
  "int_prop_2" integer,
  "long_prop_1" bigint,
  "long_prop_2" bigint,
  "dec_prop_1" numeric(13,4),
  "dec_prop_2" numeric(13,4),
  "bool_prop_1" varchar(1),
  "bool_prop_2" varchar(1),
  PRIMARY KEY ("sched_name", "trigger_name", "trigger_group")
);

CREATE TABLE "carmonit"."qrtz_triggers" (
  "sched_name" varchar(120) NOT NULL,
  "trigger_name" varchar(200) NOT NULL,
  "trigger_group" varchar(200) NOT NULL,
  "job_name" varchar(200) NOT NULL,
  "job_group" varchar(200) NOT NULL,
  "description" varchar(250),
  "next_fire_time" bigint,
  "prev_fire_time" bigint,
  "priority" integer,
  "trigger_state" varchar(16) NOT NULL,
  "trigger_type" varchar(8) NOT NULL,
  "start_time" bigint NOT NULL,
  "end_time" bigint,
  "calendar_name" varchar(200),
  "misfire_instr" smallint,
  "job_data" bytea,
  PRIMARY KEY ("sched_name", "trigger_name", "trigger_group")
);

CREATE TABLE "carmonit"."sys_config" (
  "config_id" integer GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "config_name" varchar(100) DEFAULT '',
  "config_key" varchar(100) DEFAULT '',
  "config_value" varchar(500) DEFAULT '',
  "config_type" char(1) DEFAULT 'N',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500),
  PRIMARY KEY ("config_id")
);
COMMENT ON TABLE "carmonit"."sys_config" IS '参数配置表';
COMMENT ON COLUMN "carmonit"."sys_config"."config_id" IS '参数主键';
COMMENT ON COLUMN "carmonit"."sys_config"."config_name" IS '参数名称';
COMMENT ON COLUMN "carmonit"."sys_config"."config_key" IS '参数键名';
COMMENT ON COLUMN "carmonit"."sys_config"."config_value" IS '参数键值';
COMMENT ON COLUMN "carmonit"."sys_config"."config_type" IS '系统内置（Y是 N否）';
COMMENT ON COLUMN "carmonit"."sys_config"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_config"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_config"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_config"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_config"."remark" IS '备注';

CREATE TABLE "carmonit"."sys_dept" (
  "dept_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "parent_id" bigint DEFAULT 0,
  "ancestors" varchar(50) DEFAULT '',
  "dept_name" varchar(30) DEFAULT '',
  "order_num" integer DEFAULT 0,
  "leader_id" bigint,
  "leader" varchar(100),
  "fgld_id" bigint,
  "fgld_name" varchar(100),
  "bank_name" varchar(100),
  "account" varchar(100),
  "social_code" varchar(100),
  "postal_code" varchar(100),
  "address" varchar(200),
  "phone" varchar(11),
  "email" varchar(50),
  "status" char(1) DEFAULT '0',
  "is_zbzg" char(1) DEFAULT '0',
  "is_uint" char(1) DEFAULT '0',
  "tree_leavel" integer,
  "sub_code" varchar(500),
  "dept_jc" varchar(50),
  "del_flag" char(1) DEFAULT '0',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("dept_id")
);
COMMENT ON TABLE "carmonit"."sys_dept" IS '部门表';
COMMENT ON COLUMN "carmonit"."sys_dept"."dept_id" IS '部门id';
COMMENT ON COLUMN "carmonit"."sys_dept"."parent_id" IS '父部门id';
COMMENT ON COLUMN "carmonit"."sys_dept"."ancestors" IS '祖级列表';
COMMENT ON COLUMN "carmonit"."sys_dept"."dept_name" IS '部门名称';
COMMENT ON COLUMN "carmonit"."sys_dept"."order_num" IS '显示顺序';
COMMENT ON COLUMN "carmonit"."sys_dept"."leader_id" IS '负责人id';
COMMENT ON COLUMN "carmonit"."sys_dept"."leader" IS '负责人';
COMMENT ON COLUMN "carmonit"."sys_dept"."fgld_id" IS '分管领导id';
COMMENT ON COLUMN "carmonit"."sys_dept"."fgld_name" IS '分管领导名称';
COMMENT ON COLUMN "carmonit"."sys_dept"."bank_name" IS '开户行';
COMMENT ON COLUMN "carmonit"."sys_dept"."account" IS '账号';
COMMENT ON COLUMN "carmonit"."sys_dept"."social_code" IS '部门编码';
COMMENT ON COLUMN "carmonit"."sys_dept"."postal_code" IS '父编码';
COMMENT ON COLUMN "carmonit"."sys_dept"."address" IS '通讯地址';
COMMENT ON COLUMN "carmonit"."sys_dept"."phone" IS '联系电话';
COMMENT ON COLUMN "carmonit"."sys_dept"."email" IS '邮箱';
COMMENT ON COLUMN "carmonit"."sys_dept"."status" IS '部门状态（0正常 1停用）';
COMMENT ON COLUMN "carmonit"."sys_dept"."is_zbzg" IS '是否有招标资格(0否1是)';
COMMENT ON COLUMN "carmonit"."sys_dept"."is_uint" IS '是否是单位(0否1是)';
COMMENT ON COLUMN "carmonit"."sys_dept"."tree_leavel" IS '树级别';
COMMENT ON COLUMN "carmonit"."sys_dept"."sub_code" IS '树编号';
COMMENT ON COLUMN "carmonit"."sys_dept"."dept_jc" IS '简称';
COMMENT ON COLUMN "carmonit"."sys_dept"."del_flag" IS '删除标志（0代表存在 2代表删除）';
COMMENT ON COLUMN "carmonit"."sys_dept"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_dept"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_dept"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_dept"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_dept"."tenant_id" IS '租户单位id';

CREATE TABLE "carmonit"."sys_dict_data" (
  "dict_code" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "dict_sort" integer DEFAULT 0,
  "dict_label" varchar(100) DEFAULT '',
  "dict_value" varchar(100) DEFAULT '',
  "dict_type" varchar(100) DEFAULT '',
  "css_class" varchar(100),
  "list_class" varchar(100),
  "is_default" char(1) DEFAULT 'N',
  "status" char(1) DEFAULT '0',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500),
  PRIMARY KEY ("dict_code")
);
COMMENT ON TABLE "carmonit"."sys_dict_data" IS '字典数据表';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."dict_code" IS '字典编码';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."dict_sort" IS '字典排序';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."dict_label" IS '字典标签';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."dict_value" IS '字典键值';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."dict_type" IS '字典类型';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."css_class" IS '样式属性（其他样式扩展）';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."list_class" IS '表格回显样式';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."is_default" IS '是否默认（Y是 N否）';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."status" IS '状态（0正常 1停用）';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_dict_data"."remark" IS '备注';

CREATE TABLE "carmonit"."sys_dict_type" (
  "dict_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "dict_name" varchar(100) DEFAULT '',
  "dict_type" varchar(100) DEFAULT '',
  "status" char(1) DEFAULT '0',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500),
  PRIMARY KEY ("dict_id")
);
COMMENT ON TABLE "carmonit"."sys_dict_type" IS '字典类型表';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."dict_id" IS '字典主键';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."dict_name" IS '字典名称';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."dict_type" IS '字典类型';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."status" IS '状态（0正常 1停用）';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_dict_type"."remark" IS '备注';

CREATE TABLE "carmonit"."sys_file" (
  "id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "file_name" varchar(200),
  "bucket_name" varchar(200),
  "original" varchar(256),
  "type" varchar(50),
  "file_size" bigint,
  "buss_type" varchar(50),
  "buss_name" varchar(50),
  "create_user" varchar(32),
  "create_time" timestamp,
  "update_user" varchar(32),
  "update_time" timestamp,
  "del_flag" char(1) DEFAULT '0',
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."sys_file" IS '文件管理表';
COMMENT ON COLUMN "carmonit"."sys_file"."id" IS '编号';
COMMENT ON COLUMN "carmonit"."sys_file"."file_name" IS '文件名称';
COMMENT ON COLUMN "carmonit"."sys_file"."bucket_name" IS '上传包名';
COMMENT ON COLUMN "carmonit"."sys_file"."original" IS '上传文件名称';
COMMENT ON COLUMN "carmonit"."sys_file"."type" IS '文件类型';
COMMENT ON COLUMN "carmonit"."sys_file"."file_size" IS '文件大小';
COMMENT ON COLUMN "carmonit"."sys_file"."buss_type" IS '业务类型';
COMMENT ON COLUMN "carmonit"."sys_file"."buss_name" IS '业务名称';
COMMENT ON COLUMN "carmonit"."sys_file"."create_time" IS '上传时间';
COMMENT ON COLUMN "carmonit"."sys_file"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_file"."tenant_id" IS '所属租户';

CREATE TABLE "carmonit"."sys_index_menu" (
  "id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "user_id" bigint,
  "menu_id" bigint,
  "sort" integer,
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" bigint,
  "create_time" timestamp,
  "update_by" bigint,
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."sys_index_menu" IS '用户常用菜单';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."id" IS '主键';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."user_id" IS '用户ID';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."menu_id" IS '菜单ID';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."sort" IS '排序';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."eps_id" IS '创建人所在单位或科室';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."del_flag" IS '删除标志（0存在 1删除）';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."create_by" IS '创建人';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."update_by" IS '更新人';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_index_menu"."tenant_id" IS '租户单位ID';

CREATE TABLE "carmonit"."sys_job" (
  "job_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "job_name" varchar(64) DEFAULT '' NOT NULL,
  "job_group" varchar(64) DEFAULT 'DEFAULT' NOT NULL,
  "invoke_target" varchar(500) NOT NULL,
  "cron_expression" varchar(255) DEFAULT '',
  "misfire_policy" varchar(20) DEFAULT '3',
  "concurrent" char(1) DEFAULT '1',
  "status" char(1) DEFAULT '0',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500) DEFAULT '',
  PRIMARY KEY ("job_id", "job_name", "job_group")
);
COMMENT ON TABLE "carmonit"."sys_job" IS '定时任务调度表';
COMMENT ON COLUMN "carmonit"."sys_job"."job_id" IS '任务ID';
COMMENT ON COLUMN "carmonit"."sys_job"."job_name" IS '任务名称';
COMMENT ON COLUMN "carmonit"."sys_job"."job_group" IS '任务组名';
COMMENT ON COLUMN "carmonit"."sys_job"."invoke_target" IS '调用目标字符串';
COMMENT ON COLUMN "carmonit"."sys_job"."cron_expression" IS 'cron执行表达式';
COMMENT ON COLUMN "carmonit"."sys_job"."misfire_policy" IS '计划执行错误策略（1立即执行 2执行一次 3放弃执行）';
COMMENT ON COLUMN "carmonit"."sys_job"."concurrent" IS '是否并发执行（0允许 1禁止）';
COMMENT ON COLUMN "carmonit"."sys_job"."status" IS '状态（0正常 1暂停）';
COMMENT ON COLUMN "carmonit"."sys_job"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_job"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_job"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_job"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_job"."remark" IS '备注信息';

CREATE TABLE "carmonit"."sys_job_log" (
  "job_log_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "job_name" varchar(64) NOT NULL,
  "job_group" varchar(64) NOT NULL,
  "invoke_target" varchar(500) NOT NULL,
  "job_message" varchar(500),
  "status" char(1) DEFAULT '0',
  "exception_info" varchar(2000) DEFAULT '',
  "create_time" timestamp,
  PRIMARY KEY ("job_log_id")
);
COMMENT ON TABLE "carmonit"."sys_job_log" IS '定时任务调度日志表';
COMMENT ON COLUMN "carmonit"."sys_job_log"."job_log_id" IS '任务日志ID';
COMMENT ON COLUMN "carmonit"."sys_job_log"."job_name" IS '任务名称';
COMMENT ON COLUMN "carmonit"."sys_job_log"."job_group" IS '任务组名';
COMMENT ON COLUMN "carmonit"."sys_job_log"."invoke_target" IS '调用目标字符串';
COMMENT ON COLUMN "carmonit"."sys_job_log"."job_message" IS '日志信息';
COMMENT ON COLUMN "carmonit"."sys_job_log"."status" IS '执行状态（0正常 1失败）';
COMMENT ON COLUMN "carmonit"."sys_job_log"."exception_info" IS '异常信息';
COMMENT ON COLUMN "carmonit"."sys_job_log"."create_time" IS '创建时间';

CREATE TABLE "carmonit"."sys_logininfor" (
  "info_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "user_name" varchar(50) DEFAULT '',
  "ipaddr" varchar(128) DEFAULT '',
  "login_location" varchar(255) DEFAULT '',
  "browser" varchar(50) DEFAULT '',
  "os" varchar(50) DEFAULT '',
  "status" char(1) DEFAULT '0',
  "msg" varchar(255) DEFAULT '',
  "login_time" timestamp,
  PRIMARY KEY ("info_id")
);
COMMENT ON TABLE "carmonit"."sys_logininfor" IS '系统访问记录';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."info_id" IS '访问ID';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."user_name" IS '用户账号';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."ipaddr" IS '登录IP地址';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."login_location" IS '登录地点';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."browser" IS '浏览器类型';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."os" IS '操作系统';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."status" IS '登录状态（0成功 1失败）';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."msg" IS '提示消息';
COMMENT ON COLUMN "carmonit"."sys_logininfor"."login_time" IS '访问时间';

CREATE TABLE "carmonit"."sys_menu" (
  "menu_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "menu_name" varchar(50) NOT NULL,
  "parent_id" bigint DEFAULT 0,
  "order_num" integer DEFAULT 0,
  "path" varchar(200) DEFAULT '',
  "component" varchar(255),
  "is_frame" integer DEFAULT 1,
  "is_cache" integer DEFAULT 0,
  "menu_type" char(1) DEFAULT '',
  "visible" char(1) DEFAULT '0',
  "status" char(1) DEFAULT '0',
  "perms" varchar(100),
  "icon" varchar(100) DEFAULT '#',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500) DEFAULT '',
  PRIMARY KEY ("menu_id")
);
COMMENT ON TABLE "carmonit"."sys_menu" IS '菜单权限表';
COMMENT ON COLUMN "carmonit"."sys_menu"."menu_id" IS '菜单ID';
COMMENT ON COLUMN "carmonit"."sys_menu"."menu_name" IS '菜单名称';
COMMENT ON COLUMN "carmonit"."sys_menu"."parent_id" IS '父菜单ID';
COMMENT ON COLUMN "carmonit"."sys_menu"."order_num" IS '显示顺序';
COMMENT ON COLUMN "carmonit"."sys_menu"."path" IS '路由地址';
COMMENT ON COLUMN "carmonit"."sys_menu"."component" IS '组件路径';
COMMENT ON COLUMN "carmonit"."sys_menu"."is_frame" IS '是否为外链（0是 1否）';
COMMENT ON COLUMN "carmonit"."sys_menu"."is_cache" IS '是否缓存（0缓存 1不缓存）';
COMMENT ON COLUMN "carmonit"."sys_menu"."menu_type" IS '菜单类型（M目录 C菜单 F按钮）';
COMMENT ON COLUMN "carmonit"."sys_menu"."visible" IS '菜单状态（0显示 1隐藏）';
COMMENT ON COLUMN "carmonit"."sys_menu"."status" IS '菜单状态（0正常 1停用）';
COMMENT ON COLUMN "carmonit"."sys_menu"."perms" IS '权限标识';
COMMENT ON COLUMN "carmonit"."sys_menu"."icon" IS '菜单图标';
COMMENT ON COLUMN "carmonit"."sys_menu"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_menu"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_menu"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_menu"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_menu"."remark" IS '备注';

CREATE TABLE "carmonit"."sys_notice" (
  "notice_id" integer GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "notice_title" varchar(400),
  "notice_type" char(1) NOT NULL,
  "notice_content" bytea,
  "status" char(1) DEFAULT '0',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(255),
  "buss_id" varchar(50),
  "buss_name" varchar(200),
  "tenant_id" bigint,
  PRIMARY KEY ("notice_id")
);
COMMENT ON TABLE "carmonit"."sys_notice" IS '通知公告表';
COMMENT ON COLUMN "carmonit"."sys_notice"."notice_id" IS '公告ID';
COMMENT ON COLUMN "carmonit"."sys_notice"."notice_type" IS '公告类型（1通知 2公告）';
COMMENT ON COLUMN "carmonit"."sys_notice"."notice_content" IS '公告内容';
COMMENT ON COLUMN "carmonit"."sys_notice"."status" IS '公告状态（0正常 1关闭）';
COMMENT ON COLUMN "carmonit"."sys_notice"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_notice"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_notice"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_notice"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_notice"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."sys_notice"."buss_id" IS '业务id';
COMMENT ON COLUMN "carmonit"."sys_notice"."buss_name" IS '业务名称';
COMMENT ON COLUMN "carmonit"."sys_notice"."tenant_id" IS '业务id';

CREATE TABLE "carmonit"."sys_oper_log" (
  "oper_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "title" varchar(50) DEFAULT '',
  "business_type" integer DEFAULT 0,
  "method" varchar(100) DEFAULT '',
  "request_method" varchar(10) DEFAULT '',
  "operator_type" integer DEFAULT 0,
  "oper_name" varchar(50) DEFAULT '',
  "dept_name" varchar(50) DEFAULT '',
  "oper_url" varchar(255) DEFAULT '',
  "oper_ip" varchar(128) DEFAULT '',
  "oper_location" varchar(255) DEFAULT '',
  "oper_param" text,
  "json_result" text,
  "status" integer DEFAULT 0,
  "error_msg" varchar(2000) DEFAULT '',
  "oper_time" timestamp,
  PRIMARY KEY ("oper_id")
);
COMMENT ON TABLE "carmonit"."sys_oper_log" IS '操作日志记录';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."oper_id" IS '日志主键';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."title" IS '模块标题';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."business_type" IS '业务类型（0其它 1新增 2修改 3删除）';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."method" IS '方法名称';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."request_method" IS '请求方式';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."operator_type" IS '操作类别（0其它 1后台用户 2手机端用户）';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."oper_name" IS '操作人员';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."dept_name" IS '部门名称';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."oper_url" IS '请求URL';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."oper_ip" IS '主机地址';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."oper_location" IS '操作地点';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."oper_param" IS '请求参数';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."json_result" IS '返回参数';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."status" IS '操作状态（0正常 1异常）';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."error_msg" IS '错误消息';
COMMENT ON COLUMN "carmonit"."sys_oper_log"."oper_time" IS '操作时间';

CREATE TABLE "carmonit"."sys_post" (
  "post_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "post_code" varchar(64) NOT NULL,
  "post_name" varchar(50) NOT NULL,
  "post_sort" integer NOT NULL,
  "status" char(1) NOT NULL,
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500),
  PRIMARY KEY ("post_id")
);
COMMENT ON TABLE "carmonit"."sys_post" IS '岗位信息表';
COMMENT ON COLUMN "carmonit"."sys_post"."post_id" IS '岗位ID';
COMMENT ON COLUMN "carmonit"."sys_post"."post_code" IS '岗位编码';
COMMENT ON COLUMN "carmonit"."sys_post"."post_name" IS '岗位名称';
COMMENT ON COLUMN "carmonit"."sys_post"."post_sort" IS '显示顺序';
COMMENT ON COLUMN "carmonit"."sys_post"."status" IS '状态（0正常 1停用）';
COMMENT ON COLUMN "carmonit"."sys_post"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_post"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_post"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_post"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_post"."remark" IS '备注';

CREATE TABLE "carmonit"."sys_role" (
  "role_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "role_name" varchar(30) NOT NULL,
  "role_key" varchar(100) NOT NULL,
  "role_sort" integer NOT NULL,
  "data_scope" char(1) DEFAULT '1',
  "menu_check_strictly" smallint DEFAULT 1,
  "dept_check_strictly" smallint DEFAULT 1,
  "status" char(1) NOT NULL,
  "del_flag" char(1) DEFAULT '0',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "remark" varchar(500),
  PRIMARY KEY ("role_id")
);
COMMENT ON TABLE "carmonit"."sys_role" IS '角色信息表';
COMMENT ON COLUMN "carmonit"."sys_role"."role_id" IS '角色ID';
COMMENT ON COLUMN "carmonit"."sys_role"."role_name" IS '角色名称';
COMMENT ON COLUMN "carmonit"."sys_role"."role_key" IS '角色权限字符串';
COMMENT ON COLUMN "carmonit"."sys_role"."role_sort" IS '显示顺序';
COMMENT ON COLUMN "carmonit"."sys_role"."data_scope" IS '数据范围（1：全部数据权限 2：自定数据权限 3：本部门数据权限 4：本部门及以下数据权限）';
COMMENT ON COLUMN "carmonit"."sys_role"."menu_check_strictly" IS '菜单树选择项是否关联显示';
COMMENT ON COLUMN "carmonit"."sys_role"."dept_check_strictly" IS '部门树选择项是否关联显示';
COMMENT ON COLUMN "carmonit"."sys_role"."status" IS '角色状态（0正常 1停用）';
COMMENT ON COLUMN "carmonit"."sys_role"."del_flag" IS '删除标志（0代表存在 2代表删除）';
COMMENT ON COLUMN "carmonit"."sys_role"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_role"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_role"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_role"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_role"."remark" IS '备注';

CREATE TABLE "carmonit"."sys_role_dept" (
  "role_id" bigint NOT NULL,
  "dept_id" bigint NOT NULL,
  PRIMARY KEY ("role_id", "dept_id")
);
COMMENT ON TABLE "carmonit"."sys_role_dept" IS '角色和部门关联表';
COMMENT ON COLUMN "carmonit"."sys_role_dept"."role_id" IS '角色ID';
COMMENT ON COLUMN "carmonit"."sys_role_dept"."dept_id" IS '部门ID';

CREATE TABLE "carmonit"."sys_role_menu" (
  "role_id" bigint NOT NULL,
  "menu_id" bigint NOT NULL,
  PRIMARY KEY ("role_id", "menu_id")
);
COMMENT ON TABLE "carmonit"."sys_role_menu" IS '角色和菜单关联表';
COMMENT ON COLUMN "carmonit"."sys_role_menu"."role_id" IS '角色ID';
COMMENT ON COLUMN "carmonit"."sys_role_menu"."menu_id" IS '菜单ID';

CREATE TABLE "carmonit"."sys_upgrade_info" (
  "id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "ver" varchar(64),
  "info" text,
  "back_col1" varchar(255),
  "eps_id" bigint,
  "del_flag" char(1) DEFAULT '0',
  "create_by" varchar(64),
  "create_time" timestamp,
  "update_by" varchar(64),
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("id")
);

CREATE TABLE "carmonit"."sys_user" (
  "user_id" bigint GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "user_no" bigint,
  "dept_id" bigint,
  "user_name" varchar(50) NOT NULL,
  "nick_name" varchar(50) NOT NULL,
  "user_type" varchar(2) DEFAULT '1',
  "email" varchar(50) DEFAULT '',
  "phonenumber" varchar(50) DEFAULT '',
  "sex" char(1) DEFAULT '0',
  "avatar" varchar(100) DEFAULT '',
  "password" varchar(500) DEFAULT '',
  "status" char(1) DEFAULT '0',
  "remark" varchar(500),
  "cert_entity_id" varchar(50),
  "cert_id" varchar(100),
  "buss_id" varchar(50),
  "buss_name" varchar(100),
  "eps_name" varchar(200),
  "login_ip" varchar(128) DEFAULT '',
  "login_date" timestamp,
  "image_id" varchar(50),
  "del_flag" char(1) DEFAULT '0',
  "create_by" varchar(64) DEFAULT '',
  "create_time" timestamp,
  "update_by" varchar(64) DEFAULT '',
  "update_time" timestamp,
  "tenant_id" bigint,
  PRIMARY KEY ("user_id")
);
COMMENT ON TABLE "carmonit"."sys_user" IS '用户信息表';
COMMENT ON COLUMN "carmonit"."sys_user"."user_id" IS '用户ID';
COMMENT ON COLUMN "carmonit"."sys_user"."user_no" IS '用户编码';
COMMENT ON COLUMN "carmonit"."sys_user"."dept_id" IS '部门ID';
COMMENT ON COLUMN "carmonit"."sys_user"."user_name" IS '用户账号';
COMMENT ON COLUMN "carmonit"."sys_user"."nick_name" IS '用户昵称';
COMMENT ON COLUMN "carmonit"."sys_user"."user_type" IS '用户类型（1机构用户2专家3供应商）';
COMMENT ON COLUMN "carmonit"."sys_user"."email" IS '用户邮箱';
COMMENT ON COLUMN "carmonit"."sys_user"."phonenumber" IS '手机号码';
COMMENT ON COLUMN "carmonit"."sys_user"."sex" IS '用户性别（0男 1女 2未知）';
COMMENT ON COLUMN "carmonit"."sys_user"."avatar" IS '头像地址';
COMMENT ON COLUMN "carmonit"."sys_user"."password" IS '密码';
COMMENT ON COLUMN "carmonit"."sys_user"."status" IS '帐号状态（0正常 1停用）';
COMMENT ON COLUMN "carmonit"."sys_user"."remark" IS '备注';
COMMENT ON COLUMN "carmonit"."sys_user"."cert_entity_id" IS '实体id';
COMMENT ON COLUMN "carmonit"."sys_user"."cert_id" IS '证书id(密码卡_USB)';
COMMENT ON COLUMN "carmonit"."sys_user"."buss_id" IS '业务id';
COMMENT ON COLUMN "carmonit"."sys_user"."buss_name" IS '业务名称';
COMMENT ON COLUMN "carmonit"."sys_user"."eps_name" IS '单位名称';
COMMENT ON COLUMN "carmonit"."sys_user"."login_ip" IS '最后登录IP';
COMMENT ON COLUMN "carmonit"."sys_user"."login_date" IS '最后登录时间';
COMMENT ON COLUMN "carmonit"."sys_user"."del_flag" IS '删除标志（0代表存在 2代表删除）';
COMMENT ON COLUMN "carmonit"."sys_user"."create_by" IS '创建者';
COMMENT ON COLUMN "carmonit"."sys_user"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."sys_user"."update_by" IS '更新者';
COMMENT ON COLUMN "carmonit"."sys_user"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."sys_user"."tenant_id" IS '租户单位id';

CREATE TABLE "carmonit"."sys_user_post" (
  "user_id" bigint NOT NULL,
  "post_id" bigint NOT NULL,
  PRIMARY KEY ("user_id", "post_id")
);
COMMENT ON TABLE "carmonit"."sys_user_post" IS '用户与岗位关联表';
COMMENT ON COLUMN "carmonit"."sys_user_post"."user_id" IS '用户ID';
COMMENT ON COLUMN "carmonit"."sys_user_post"."post_id" IS '岗位ID';

CREATE TABLE "carmonit"."sys_user_role" (
  "user_id" bigint NOT NULL,
  "role_id" bigint NOT NULL,
  PRIMARY KEY ("user_id", "role_id")
);
COMMENT ON TABLE "carmonit"."sys_user_role" IS '用户和角色关联表';
COMMENT ON COLUMN "carmonit"."sys_user_role"."user_id" IS '用户ID';
COMMENT ON COLUMN "carmonit"."sys_user_role"."role_id" IS '角色ID';

CREATE TABLE "carmonit"."t_disaster_threshold" (
  "id" integer GENERATED BY DEFAULT AS IDENTITY NOT NULL,
  "province" varchar(10),
  "city" varchar(10),
  "county" varchar(10),
  "road_code" varchar(10),
  "road_name" varchar(50),
  "org_code" varchar(50),
  "org_name" varchar(50),
  "impact_level" char(1),
  "section_num" integer,
  "start_pile_no" varchar(50),
  "end_pile_no" varchar(50),
  "section_state" varchar(50),
  "f_twenty_four" numeric(10,2),
  "f_three" numeric(10,2),
  "g_twenty_four" numeric(10,2),
  "g_three" numeric(10,2),
  "t_twenty_four" numeric(10,2),
  "t_three" numeric(10,2),
  "linestring" text,
  "creator" varchar(50),
  "create_time" timestamp,
  "updator" varchar(50),
  "update_time" timestamp,
  "maintain_station" varchar(255),
  "maintain_director" varchar(255),
  "engineer_manager" varchar(255),
  "vice_president" varchar(255),
  "general_manager" varchar(255),
  PRIMARY KEY ("id")
);
COMMENT ON TABLE "carmonit"."t_disaster_threshold" IS '高速公路灾害天气（汛期）路段分级分类管控阈值表';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."province" IS '省份';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."city" IS '地市';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."county" IS '区县';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."road_code" IS '路线编号';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."road_name" IS '路线名称';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."org_code" IS '路段管理单位编号';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."org_name" IS '路段管理单位名称';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."impact_level" IS '影响等级(0: 有影响, 1: 影响较大, 2: 影响严重)';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."section_num" IS '路段序号';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."start_pile_no" IS '起点桩号';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."end_pile_no" IS '终点桩号';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."section_state" IS '路段情况';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."f_twenty_four" IS 'F24';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."f_three" IS 'F3';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."g_twenty_four" IS 'G24';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."g_three" IS 'G3';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."t_twenty_four" IS 'T24';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."t_three" IS 'T3';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."linestring" IS '路径';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."creator" IS '创建人';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."create_time" IS '创建时间';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."updator" IS '更新人';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."update_time" IS '更新时间';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."maintain_station" IS '管养站及站长联系方式';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."maintain_director" IS '管养所及所长联系方式';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."engineer_manager" IS '工程部经理联系方式';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."vice_president" IS '分管副总及联系方式';
COMMENT ON COLUMN "carmonit"."t_disaster_threshold"."general_manager" IS '总经理及联系方式';

CREATE TABLE "carmonit"."zdata_location_dict" (
  "id" integer NOT NULL,
  "type" varchar(64) NOT NULL,
  "name" varchar(128),
  "raw_code" varchar(128) NOT NULL,
  "standard_code" varchar(128),
  "roadcode" varchar(128),
  "roadname" varchar(128),
  "sectioncode" varchar(128),
  "sectionname" varchar(128),
  "tollcode" varchar(128),
  "tollname" varchar(128),
  "orgcode" varchar(128),
  "orgname" varchar(128),
  "created_at" timestamp,
  "updated_at" timestamp,
  "latitude" numeric(20,17),
  "longitude" numeric(20,17),
  "pile_no_k" varchar(200),
  "pile_no" varchar(200),
  "remark" varchar(100),
  "direction" varchar(8),
  PRIMARY KEY ("id")
);

CREATE TABLE "carmonit"."zdata_trail_fitting" (
  "cid" varchar(100) NOT NULL,
  "enaxlecount" smallint,
  "entime" timestamp,
  "entolllaneid" text,
  "entollstationid" text,
  "entollstationname" text,
  "envehicleclass" smallint,
  "envehicleid" text,
  "envehicletype" smallint,
  "enweight" integer,
  "extime" timestamp,
  "extolllaneid" text,
  "extollstationid" text,
  "extollstationname" text,
  "exvehicleclass" smallint,
  "exvehicleid" text,
  "exvehicletype" smallint,
  "exweight" integer,
  "trailpoints" text NOT NULL,
  PRIMARY KEY ("cid")
);
COMMENT ON TABLE "carmonit"."zdata_trail_fitting" IS '车辆出入口拟合轨迹表（日分区，按 extime 分区）';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."cid" IS '轨迹唯一标识（cid）';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."enaxlecount" IS '入口车轴数';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."entime" IS '入口时间';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."entolllaneid" IS '入口车道编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."entollstationid" IS '入口收费站编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."entollstationname" IS '入口收费站名称';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."envehicleclass" IS '入口车型分类（收费车型）';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."envehicleid" IS '入口车辆编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."envehicletype" IS '入口车辆类型代码';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."enweight" IS '入口称重（kg）';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."extime" IS '出口时间（分区键）';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."extolllaneid" IS '出口车道编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."extollstationid" IS '出口收费站编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."extollstationname" IS '出口收费站名称';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."exvehicleclass" IS '出口车型分类（收费车型）';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."exvehicleid" IS '出口车辆编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."exvehicletype" IS '出口车辆类型代码';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."exweight" IS '出口称重（kg）';
COMMENT ON COLUMN "carmonit"."zdata_trail_fitting"."trailpoints" IS '拟合轨迹点集合';

CREATE TABLE "carmonit"."zdata_trail_tracks" (
  "uuid" varchar(255),
  "type" smallint,
  "point_count" integer,
  "plate_key" varchar(255),
  "enter_time" timestamp,
  "exit_time" timestamp,
  "trail_points" text,
  "create_time" timestamp,
  "enter_locationcode" varchar(255),
  "exit_locationcode" varchar(255),
  "track_josn" text,
  "enaxlecount" integer,
  "entolllaneid" varchar(500),
  "entollstationid" varchar(500),
  "entollstationname" varchar(500),
  "envehicleclass" varchar(10),
  "envehicleid" varchar(100),
  "envehicletype" varchar(10),
  "enweight" numeric(19,2),
  "extolllaneid" varchar(500),
  "extollstationid" varchar(500),
  "extollstationname" varchar(255),
  "exvehicleclass" varchar(10),
  "exvehicleid" varchar(100),
  "exvehicletype" varchar(10),
  "exweight" numeric(19,2),
  "start_lon" varchar(200),
  "strat_lat" varchar(200),
  "end_lon" varchar(200),
  "end_lat" varchar(200)
);
COMMENT ON TABLE "carmonit"."zdata_trail_tracks" IS '轨迹数据表（分区父表，按 enter_time 月度分区，uuid 哈希分布）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."uuid" IS '唯一标识符（分布键，用于保证轨迹全局唯一）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."type" IS '轨迹类型（如 0=不完整, 1=完整，后续可扩展更多状态码）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."point_count" IS '轨迹点数量（记录该轨迹包含多少个点）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."plate_key" IS '车牌唯一标识（可脱敏/加密存储，用于车辆关联）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."enter_time" IS '进入时间（分区键，月度分区粒度）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."exit_time" IS '离开时间（轨迹结束时间）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."trail_points" IS '轨迹点集合，推荐存 JSON 格式，包含坐标/时间/速度等信息';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."create_time" IS '记录创建时间（默认 NOW()，用于数据入库追踪）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."enter_locationcode" IS '进入位置code';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."exit_locationcode" IS '离开位置code';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."track_josn" IS '集合详情';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."enaxlecount" IS '入口车轴数';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."entolllaneid" IS '入口车道编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."entollstationid" IS '入口收费站编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."entollstationname" IS '入口收费站名称';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."envehicleclass" IS '入口车型分类（收费车型）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."envehicleid" IS '入口车辆编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."envehicletype" IS '入口车辆类型代码';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."enweight" IS '入口称重（kg）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."extolllaneid" IS '出口车道编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."extollstationid" IS '出口收费站编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."extollstationname" IS '出口收费站名称';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."exvehicleclass" IS '出口车型分类';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."exvehicleid" IS '出口车辆编号';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."exvehicletype" IS '出口车辆类型代码';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."exweight" IS '出口称重（kg）';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."start_lon" IS '起点信息';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."strat_lat" IS '入口收费站维度';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."end_lon" IS '终点信息';
COMMENT ON COLUMN "carmonit"."zdata_trail_tracks"."end_lat" IS '出口收费站维度';
